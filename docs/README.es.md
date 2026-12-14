# TrailerOnly

Complemento ligero para Jellyfin que crea fichas de películas cuyas carpetas contienen **únicamente tráileres locales**.

Si Trailarr descarga un tráiler pero Jellyfin no muestra la película hasta que llega el archivo completo, TrailerOnly permite mostrar su ficha, metadatos y tráileres antes de ese momento. Incluye compilaciones nativas para Jellyfin **10.11.x y 12.4.x** y no necesita otro contenedor ni vídeos ficticios.

## Instalación

Una vez publicada la primera versión:

1. Abre **Panel de control → Complementos → Repositorios**.
2. Añade **TrailerOnly** con esta dirección:

   ```text
   https://github.com/masterhardisk/TrailerOnly/releases/latest/download/manifest.json
   ```

3. Instálalo desde el catálogo y reinicia Jellyfin.
4. Escanea tu biblioteca de tipo **Películas**.

Si actualizas desde la versión 0.1.0.1, reinicia Jellyfin y escanea la biblioteca: las fichas existentes pasarán a ser virtuales sin cambiar sus IDs ni tener que borrarlas y crearlas de nuevo.

Si una ficha existente se queda sin tráileres locales tras reemplazar sus metadatos, actualiza el complemento, reinicia y escanea la biblioteca de Películas. TrailerOnly recupera las fichas aunque hayan perdido su marca interna, conserva el ID de la película y reconstruye los tráileres reproducibles.

No requiere configuración adicional. Mantén activados tus proveedores habituales de metadatos e imágenes.

También puedes descargar el ZIP desde [Releases](https://github.com/masterhardisk/TrailerOnly/releases/latest), detener Jellyfin y extraer su DLL en una subcarpeta `TrailerOnly_<versión>` del directorio de complementos. En la imagen oficial de Docker suele ser `/config/plugins/TrailerOnly_<versión>/`. Sustituye `<versión>` por la versión descargada, por ejemplo `TrailerOnly_0.1.0.12`. Después, inicia Jellyfin y escanea la biblioteca.

## Organización de los archivos

Utiliza una carpeta por película. Ambos ejemplos funcionan:

```text
Películas/
├── Voltron (2027)/
│   ├── Voltron (2027)-trailer.mkv
│   └── Voltron (2027) 2-trailer.mkv
└── Narnia (2027)/
    └── trailers/
        ├── Tráiler oficial.mp4
        └── Teaser.mp4
```

Dentro de `trailers/`, los vídeos pueden tener cualquier nombre. Fuera de esa subcarpeta deben seguir las convenciones de Jellyfin, como `-trailer`, `.trailer`, `_trailer` o `trailer.mp4`. Los archivos vacíos y las descargas `.part` no cuentan.

Para mejorar la identificación, utiliza título y año. También se admiten identificadores reales en el nombre de la carpeta, por ejemplo `Título (2027) [tmdbid-12345]` o `[imdbid-tt1234567]`; sustituye los números de ejemplo por el ID correcto. Puedes utilizar **Identificar** en Jellyfin.

## Funcionamiento y límites

- Se crea una ficha de película marcada como virtual y provisional, excluida de **Recién añadidas** en Jellyfin. Los tráileres se exponen mediante la API habitual de Jellyfin.
- Los clientes que excluyen elementos virtuales también ocultarán estas fichas en su catálogo normal. El botón para ver tráileres depende del cliente. El complemento no puede añadir botones a una aplicación que no los implemente.
- Al llegar la película completa, el siguiente escaneo deja su gestión al detector normal de Jellyfin. Su ID puede cambiar y no se garantiza conservar favoritos o listas de la ficha provisional.
- Las altas y bajas de tráileres se actualizan con los escaneos. Si tu almacenamiento no admite avisos de cambios, configura escaneos periódicos en Jellyfin.
- Crea fichas únicamente en bibliotecas de Películas con una carpeta por título. No está pensado para bibliotecas mixtas ni tráileres sueltos en la raíz. El filtro de Recién añadidas también excluye series existentes sin episodios reproducibles; no crea series ni episodios.
- Una película completa, un archivo `.disc` o una subcarpeta desconocida impiden crear la ficha provisional. Las carpetas reconocidas de extras están permitidas.
- Los proveedores de Jellyfin necesitan acceso a Internet y una coincidencia válida para descargar metadatos e imágenes. El complemento no importa `movie.nfo` ni el `poster.jpg` genérico para estas fichas provisionales; puedes usar los proveedores remotos o el editor de Jellyfin.
- Internamente, la ficha utiliza un tráiler existente como referencia. No se crean vídeos falsos ni archivos `.disc`, ni se mueven o renombran tus archivos. Si eliminas ese tráiler de referencia, el ID puede cambiar.

## Actualizaciones y desinstalación

GitHub Actions publica automáticamente el ZIP y el manifiesto con cada cambio subido a `main`. Jellyfin utiliza el repositorio para ofrecer actualizaciones; reinícialo después de instalarlas. Las direcciones de descarga estarán disponibles tras la primera publicación correcta.

Para desinstalar, elimina el complemento, reinicia y vuelve a escanear. Los tráileres permanecen en disco. No utilices **Eliminar contenido multimedia** para desinstalarlo: esa orden de Jellyfin elimina archivos.

Consulta el [README en inglés](../README.md) para diagnóstico, compilación, pruebas y detalles del flujo de publicación. Código disponible bajo [GPL v3 o posterior](../LICENSE).

Las respuestas nativas de **Recién añadidas** se filtran para excluir películas provisionales, archivos de tráiler y series sin episodios reproducibles, aunque falten las marcas de clasificación. Las fichas y la reproducción de sus tráileres permanecen disponibles.

Jellyfin elige automáticamente la compilación adecuada desde el manifiesto. En instalaciones manuales, el ZIP terminado en `_Jellyfin12` corresponde a Jellyfin 12.4 (.NET 10); el otro es para 10.11 (.NET 9). Jellyfin 12.4 eliminó la API antigua `ExtraIds`: después de actualizar desde una versión anterior, reinicia y escanea Películas para reconstruir los tráileres asociados.
