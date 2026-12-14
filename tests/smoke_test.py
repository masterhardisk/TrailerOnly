#!/usr/bin/env python3
"""Exercise TrailerOnly in a disposable Jellyfin 10.11.0 server, never an existing server."""
import argparse
import json
from pathlib import Path
import secrets
import shutil
import socket
import sqlite3
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request


class Server:
    def __init__(self, args, folder):
        self.args, self.folder, self.token = args, folder, None
        self.process, self.log = None, None
        with socket.socket() as sock:
            sock.bind(('127.0.0.1', 0))
            self.port = sock.getsockname()[1]
        config = folder / 'config'
        config.mkdir()
        (config / 'network.xml').write_text(
            '<NetworkConfiguration>'
            f'<InternalHttpPort>{self.port}</InternalHttpPort>'
            f'<PublicHttpPort>{self.port}</PublicHttpPort>'
            '<EnableIPv6>false</EnableIPv6><EnableRemoteAccess>false</EnableRemoteAccess>'
            '<AutoDiscovery>false</AutoDiscovery>'
            '<LocalNetworkAddresses><string>127.0.0.1</string></LocalNetworkAddresses>'
            '</NetworkConfiguration>')
        plugins = folder / 'data/plugins/TrailerOnly_0.1.0.0'
        plugins.mkdir(parents=True)
        shutil.copy2(args.legacy_plugin or args.plugin, plugins)

    def start(self):
        self.log = (self.folder / 'server.log').open('ab')
        self.process = subprocess.Popen([
            self.args.dotnet, str(self.args.server), '--nowebclient', '--nonetchange',
            '--datadir', str(self.folder / 'data'), '--configdir', str(self.folder / 'config'),
            '--cachedir', str(self.folder / 'cache'), '--logdir', str(self.folder / 'logs'),
            '--ffmpeg', str(self.args.ffmpeg)], stdout=self.log, stderr=subprocess.STDOUT)
        deadline = time.monotonic() + 90
        while time.monotonic() < deadline:
            if self.process.poll() is not None:
                raise AssertionError('Temporary Jellyfin exited. Check the supplied server/FFmpeg versions.')
            try:
                info = self.request('/System/Info/Public')
                if 'Version' not in info:  # The startup-only endpoint uses a different response format.
                    time.sleep(0.1)
                    continue
                assert info['Version'] == self.args.server_version, 'Use the requested Jellyfin version for this smoke test'
                return
            except (OSError, urllib.error.HTTPError):
                time.sleep(0.1)  # Bounded readiness polling, not a synchronization delay.
        raise AssertionError('Temporary server startup timed out')

    def stop(self):
        if self.process is not None and self.process.poll() is None:
            self.process.terminate()
            try:
                self.process.wait(timeout=20)
            except subprocess.TimeoutExpired:
                self.process.kill()
                self.process.wait(timeout=10)
        if self.log is not None:
            self.log.close()

    def request(self, path, body=None, method=None):
        headers = {'Authorization': 'MediaBrowser Client="TrailerOnly smoke", Device="Local", '
                   'DeviceId="traileronly-smoke", Version="0.1"'}
        if self.token:
            headers['Authorization'] += f', Token="{self.token}"'
        if body is not None:
            headers['Content-Type'] = 'application/json'
        request = urllib.request.Request(f'http://127.0.0.1:{self.port}' + path,
                                         data=None if body is None else json.dumps(body).encode(),
                                         headers=headers, method=method)
        with urllib.request.urlopen(request, timeout=60) as response:
            data = response.read()
            return json.loads(data) if data else None

    def scan(self):
        def task():
            return next(t for t in self.request('/ScheduledTasks') if t['Key'] == 'RefreshLibrary')

        deadline = time.monotonic() + 90
        before = task()
        while before['State'] != 'Idle':
            if time.monotonic() >= deadline:
                raise AssertionError('Previous library scan timed out')
            time.sleep(0.1)
            before = task()
        previous = before.get('LastExecutionResult')
        self.request('/Library/Refresh', {}, 'POST')
        while time.monotonic() < deadline:
            scan = task()
            result = scan.get('LastExecutionResult')
            # Refresh is queued asynchronously: Idle alone may describe the previous run.
            if scan['State'] == 'Idle' and result and result != previous:
                assert result['Status'] == 'Completed', result
                return self.movies()
            time.sleep(0.1)
        raise AssertionError('Library scan timed out')

    def movies(self):
        return self.request('/Items?Recursive=true&IncludeItemTypes=Movie'
                            '&Fields=Path,ProviderIds,LocalTrailerCount')['Items']


def check_native_hls(server, user_id, trailer):
    info = server.request(f'/Items/{trailer["Id"]}/PlaybackInfo?userId={user_id}')
    source_id = info['MediaSources'][0]['Id']
    negotiated = server.request(f'/Items/{trailer["Id"]}/PlaybackInfo', {
        'UserId': user_id, 'MediaSourceId': source_id, 'SubtitleStreamIndex': -1,
        'EnableDirectPlay': False, 'EnableDirectStream': True, 'EnableTranscoding': True,
        'AllowVideoStreamCopy': True, 'AllowAudioStreamCopy': False, 'MaxAudioChannels': 2,
        'MaxStreamingBitrate': 30000000,
        'DeviceProfile': {
            'Name': 'FinityStream AVPlayer', 'MaxStreamingBitrate': 30000000,
            'DirectPlayProfiles': [], 'SubtitleProfiles': [],
            'TranscodingProfiles': [{
                'Type': 'Video', 'Context': 'Streaming', 'Protocol': 'hls',
                'Container': 'mp4', 'VideoCodec': 'h264', 'AudioCodec': 'aac',
                'EnableSubtitlesInManifest': False,
            }],
        },
    })
    path = negotiated['MediaSources'][0]['TranscodingUrl']
    assert path.startswith('/') and not path.startswith('//')
    assert urllib.parse.urlsplit(path).path.endswith('.m3u8')
    url = f'http://127.0.0.1:{server.port}' + path
    headers = {'Authorization': f'MediaBrowser Token="{server.token}"'}
    for _ in range(2):
        with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=30) as response:
            playlist = response.read().decode()
        assert playlist.startswith('#EXTM3U')
        resource = next(line for line in playlist.splitlines() if line and not line.startswith('#'))
        url = urllib.parse.urljoin(url, resource)
        if '#EXTINF:' in playlist:
            with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=30) as response:
                assert response.read(), 'HLS video segment must contain media'
            return
    raise AssertionError('No media playlist returned for the recovered trailer')


def named(items, title):
    matches = [item for item in items if item['Name'].split(' (')[0] == title]
    assert len(matches) == 1, (title, items)
    return matches[0]


def run(args):
    with tempfile.TemporaryDirectory(prefix='traileronly-smoke-') as temporary:
        folder = Path(temporary)
        server = Server(args, folder)
        try:
            server.start()
            password = secrets.token_urlsafe(24)
            server.request('/Startup/User')
            server.request('/Startup/User', {'Name': 'traileronly-test', 'Password': password})
            server.request('/Startup/Complete', {}, 'POST')
            auth = server.request('/Users/AuthenticateByName', {'Username': 'traileronly-test', 'Pw': password})
            server.token, user_id = auth['AccessToken'], auth['User']['Id']
            assert any(p['Name'] == 'TrailerOnly' and p['Status'] == 'Active'
                       for p in server.request('/Plugins')), 'TrailerOnly did not load'
            sample = folder / 'sample.mp4'
            subprocess.run([str(args.ffmpeg), '-hide_banner', '-loglevel', 'error', '-y',
                            '-f', 'lavfi', '-i', 'color=c=black:s=64x64:d=1', '-c:v', 'libx264',
                            str(sample)], check=True)
            media = sample.read_bytes()
            root = folder / 'movies'
            root.mkdir()
            layouts = {
                'Voltron (2027)': ['Voltron (2027)-trailer.mp4', 'Voltron (2027) 2-trailer.mp4'],
                'Narnia (2027)': ['trailers/Official.mp4', 'trailers/Teaser.mp4'],
                'Regular (2020)': ['Regular (2020).mp4'],
                'Identified (2027) [tmdbid-12345]': ['trailer.mp4'],
                'Ignored (2027)': ['trailer.mp4'],
                'Empty (2028)': [],
            }
            for title, files in layouts.items():
                directory = root / title
                directory.mkdir()
                for name in files:
                    dest = directory / name
                    dest.parent.mkdir(parents=True, exist_ok=True)
                    dest.write_bytes(media)
            (root / 'Ignored (2027)' / '.ignore').write_text('')
            options = {'EnableRealtimeMonitor': False, 'SaveLocalMetadata': False,
                       'EnableInternetProviders': False,
                       'TypeOptions': [{'Type': kind, 'MetadataFetchers': [], 'ImageFetchers': []}
                                       for kind in ['Movie', 'Trailer']]}
            server.request('/Library/VirtualFolders?name=Smoke&collectionType=movies&paths='
                           + urllib.parse.quote(str(root)) + '&refreshLibrary=false', {'LibraryOptions': options})
            items = server.scan()
            assert len(items) == 4, items
            voltron, narnia = named(items, 'Voltron'), named(items, 'Narnia')
            assert voltron['IsPlaceHolder'] and narnia['IsPlaceHolder']
            latest_path = f'/Items/Latest?userId={user_id}&IncludeItemTypes=Movie&GroupItems=false'
            if args.legacy_plugin:
                before = server.request(latest_path)
                assert any(item['Id'] == voltron['Id'] for item in before), 'Legacy plugin must reproduce the bug'
                server.stop()
                shutil.copy2(args.plugin, folder / 'data/plugins/TrailerOnly_0.1.0.0/Jellyfin.Plugin.TrailerOnly.dll')
                server.start()
                items = server.scan()
                assert named(items, 'Voltron')['Id'] == voltron['Id']
                assert named(items, 'Narnia')['Id'] == narnia['Id']
                print('PASS: upgrade preserves existing movie IDs')
            latest = server.request(latest_path)
            assert named(latest, 'Regular')
            assert all(item['Id'] not in {voltron['Id'], narnia['Id']} for item in latest)
            virtual = server.request('/Items?Recursive=true&IncludeItemTypes=Movie&LocationTypes=Virtual')['Items']
            assert named(virtual, 'Voltron')['Id'] == voltron['Id']
            assert named(virtual, 'Narnia')['Id'] == narnia['Id']
            visible = server.request('/Items?Recursive=true&IncludeItemTypes=Movie&ExcludeLocationTypes=Virtual')['Items']
            assert [item['Name'] for item in visible] == ['Regular (2020)']
            print('PASS: placeholders remain queryable and are excluded from native Recently Added')
            assert voltron['LocalTrailerCount'] == narnia['LocalTrailerCount'] == 2
            assert not named(items, 'Regular').get('IsPlaceHolder')
            identified = named(items, 'Identified')
            assert identified['ProviderIds']['Tmdb'] == '12345'
            assert identified['ProductionYear'] == 2027
            trailers = server.request(f'/Items/{narnia["Id"]}/LocalTrailers?userId={user_id}')
            assert len(trailers) == 2
            playback = server.request(f'/Items/{trailers[0]["Id"]}/PlaybackInfo?userId={user_id}')
            assert playback['MediaSources'][0]['MediaStreams']
            stream = urllib.request.Request(
                f'http://127.0.0.1:{server.port}/Videos/{trailers[0]["Id"]}/stream?static=true',
                headers={'Authorization': f'MediaBrowser Token="{server.token}"'})
            with urllib.request.urlopen(stream, timeout=30) as response:
                assert response.read() == media, 'Native trailer stream must return the test video'
            assert named(server.scan(), 'Voltron')['Id'] == voltron['Id']
            print('PASS: movie queries, folder IDs, ignored/empty folders, trailer API and video stream')

            # Reproduce a legacy placeholder whose custom provider marker was
            # lost during metadata replacement. Modify only this disposable DB,
            # with its server stopped, never a user's library.
            server.stop()
            database = next((folder / 'data').rglob('jellyfin.db'))
            with sqlite3.connect(database) as connection:
                for movie in [voltron, narnia]:
                    connection.execute(
                        'DELETE FROM BaseItemProviders WHERE ProviderId = ? AND ItemId IN '
                        "(SELECT Id FROM BaseItems WHERE replace(lower(Id), '-', '') = ?)",
                        ('TrailerOnly', movie['Id'].replace('-', '').lower()))
                    movie_id = movie['Id'].replace('-', '').lower()
                    if args.server_version == '10.11.0':
                        changed = connection.execute(
                            "UPDATE BaseItems SET IsVirtualItem = 0, ExtraIds = NULL "
                            "WHERE replace(lower(Id), '-', '') = ?", (movie_id,)).rowcount
                    else:
                        # Jellyfin 12 stores ownership on the extra, not in an ExtraIds column.
                        connection.execute("UPDATE BaseItems SET OwnerId = NULL "
                            "WHERE replace(lower(OwnerId), '-', '') = ?", (movie_id,))
                        changed = connection.execute("UPDATE BaseItems SET IsVirtualItem = 0 "
                            "WHERE replace(lower(Id), '-', '') = ?", (movie_id,)).rowcount
                    assert changed == 1
            server.start()
            broken = named(server.movies(), 'Voltron')
            assert broken['LocalTrailerCount'] == 0
            assert 'TrailerOnly' not in broken['ProviderIds']
            for latest_route in [latest_path,
                    f'/Users/{user_id}/Items/Latest?IncludeItemTypes=Movie&GroupItems=false']:
                before_repair = server.request(latest_route)
                assert all(item['Id'] not in {voltron['Id'], narnia['Id']} for item in before_repair)
                assert named(before_repair, 'Regular')
            print('PASS: native latest routes exclude unclassified trailer anchors before a repair scan')
            items = server.scan()
            for previous, name in [(voltron, 'Voltron'), (narnia, 'Narnia')]:
                repaired = named(items, name)
                assert repaired['Id'] == previous['Id']
                assert repaired['LocalTrailerCount'] == 2
                trailers = server.request(f'/Items/{repaired["Id"]}/LocalTrailers?userId={user_id}')
                assert len(trailers) == 2
                assert all(t['Id'] != repaired['Id'] for t in trailers)
                playback = server.request(f'/Items/{trailers[0]["Id"]}/PlaybackInfo?userId={user_id}')
                assert playback['MediaSources'][0]['MediaStreams']
                check_native_hls(server, user_id, trailers[0])
            assert all(item['Id'] not in {voltron['Id'], narnia['Id']} for item in server.request(latest_path))
            print('PASS: scan repairs markerless placeholders; native trailer IDs negotiate HLS and return video segments')

            extra = root / 'Voltron (2027)' / 'AAA-trailer.mp4'
            extra.write_bytes(media)
            items = server.scan()
            assert named(items, 'Voltron')['Id'] == voltron['Id']
            assert named(items, 'Voltron')['LocalTrailerCount'] == 3
            extra.unlink()
            assert named(server.scan(), 'Voltron')['LocalTrailerCount'] == 2
            print('PASS: repeated scans and trailer additions/removals preserve the entry')

            tv_root = folder / 'shows'
            show = tv_root / 'Harry Potter'
            (show / 'trailers').mkdir(parents=True)
            (show / 'trailers' / 'Official.mp4').write_bytes(media)
            tv_options = dict(options)
            tv_options['TypeOptions'] = [{'Type': kind, 'MetadataFetchers': [], 'ImageFetchers': []}
                                        for kind in ['Series', 'Season', 'Episode']]
            server.request('/Library/VirtualFolders?name=TV&collectionType=tvshows&paths='
                           + urllib.parse.quote(str(tv_root)) + '&refreshLibrary=false', {'LibraryOptions': tv_options})
            server.scan()
            series = server.request('/Items?Recursive=true&IncludeItemTypes=Series')['Items']
            harry = named(series, 'Harry Potter')
            series_latest = f'/Items/Latest?userId={user_id}&IncludeItemTypes=Series&GroupItems=false'
            assert all(item['Id'] != harry['Id'] for item in server.request(series_latest))
            episode = show / 'Season 1' / 'Harry Potter S01E01.mp4'
            episode.parent.mkdir()
            episode.write_bytes(media)
            server.scan()
            assert named(server.request(series_latest), 'Harry Potter')['Id'] == harry['Id']
            episode.unlink()
            server.scan()
            assert all(item['Id'] != harry['Id'] for item in server.request(series_latest))
            print('PASS: trailer-only series stay out of Latest; real episodes restore visibility; removing them hides it again')

            server.stop()
            server.start()
            items = server.scan()
            assert named(items, 'Voltron')['Id'] == voltron['Id']
            assert named(items, 'Narnia')['LocalTrailerCount'] == 2
            assert all(item['Id'] not in {voltron['Id'], narnia['Id']} for item in server.request(latest_path))
            print('PASS: movie and native trailers persist across a server restart')

            full = root / 'Voltron (2027)' / 'Voltron (2027).mp4'
            full.write_bytes(media)
            items = server.scan()
            assert len(items) == 4
            normal = named(items, 'Voltron')
            assert not normal.get('IsPlaceHolder') and normal['Path'] == str(full)
            assert normal['LocalTrailerCount'] == 2
            assert named(server.request(latest_path), 'Voltron')['Id'] == normal['Id']
            assert (full.parent / 'Voltron (2027)-trailer.mp4').is_file()
            full.unlink()
            assert named(server.scan(), 'Voltron')['IsPlaceHolder']
            print('PASS: full movie takes over without duplicates; removing it restores the placeholder')

            for trailer in (root / 'Narnia (2027)' / 'trailers').glob('*.mp4'):
                trailer.unlink()
            assert len(server.scan()) == 3
            print('PASS: removing the final trailer removes the movie entry')
        except Exception:
            shutil.copy2(folder / 'server.log', Path(tempfile.gettempdir()) / 'traileronly-smoke-failure.log')
            raise
        finally:
            server.stop()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--server', required=True, type=Path)
    parser.add_argument('--server-version', default='10.11.0', choices=['10.11.0', '12.4.0'])
    parser.add_argument('--ffmpeg', required=True, type=Path)
    parser.add_argument('--dotnet', default='dotnet')
    parser.add_argument('--legacy-plugin', type=Path, help='Optional old DLL to verify upgrade of existing entries')
    parser.add_argument('--plugin', type=Path, default=Path(__file__).parents[1]
                        / 'bin/Release/net9.0/Jellyfin.Plugin.TrailerOnly.dll')
    args = parser.parse_args()
    for path in [args.server, args.ffmpeg, args.plugin] + ([args.legacy_plugin] if args.legacy_plugin else []):
        if not path.is_file():
            parser.error(f'File not found: {path}')
    run(args)
