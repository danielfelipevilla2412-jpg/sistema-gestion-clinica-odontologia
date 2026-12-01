# Informe de implementación: demo pública y recursos SmileTrack

## Alcance implementado

- Se agregó la ruta pública `/demo`, con un controlador independiente que no inyecta el contexto de base de datos.
- La demostración permite recorrer un caso ficticio y explorar cinco roles: paciente, recepcionista, auxiliar, profesional y administrador. Las acciones se simulan localmente; el progreso se conserva solo en `sessionStorage` de esa pestaña.
- Se añadieron accesos desde la página principal, navegación pública y tarjetas de recursos. La interfaz incluye estados pendientes para los archivos que no están disponibles.
- Se configuraron tipos MIME para APK, PDF, PPTX, WebP y SVG, y descarga como adjunto para el APK cuando exista.
- Se excluyeron `App_Data/` y `private_uploads/` del contexto Docker para no copiar esos datos privados en una imagen.
- Se corrigió el singular y plural del resumen del rol administrador en español e inglés.

## Recursos no publicados

La revisión del repositorio no encontró un APK, proyecto cliente Android, manual, presentación, folleto ni imagen QR verificable. Por ello, no se generaron archivos ni se habilitaron enlaces ficticios. El QR proporcionado conduce a un recurso de edición de Canva cuyo acceso anónimo respondió 403; no se publicó ese destino.

Cuando se entreguen y verifiquen los archivos, las ubicaciones previstas son:

- APK: `wwwroot/descargas/app/smiletrack.apk`
- Manual: `wwwroot/descargas/documentos/manual-usuario.pdf`
- Presentación: `wwwroot/descargas/documentos/presentacion-smiletrack.pdf` y/o `.pptx`
- QR: `wwwroot/descargas/folleto/qr-folleto.webp`
- Folleto opcional: `wwwroot/descargas/folleto/folleto-smiletrack.pdf`

Antes de habilitar los botones pendientes, validar la firma, versión y compatibilidad del APK; revisar el contenido de cada documento; y confirmar que el QR y cualquier folleto tengan una URL pública de solo lectura.

## Validación

- Build final aislado: correcto, 0 advertencias y 0 errores.
- JavaScript: `node --check` correcto.
- Pruebas focalizadas de `DemoController`: 2 aprobadas.
- Suite no integrada: 658 pruebas ejecutadas; 656 aprobadas y 2 fallidas:
  - `ReportesApiControllerTests.GetResumen_RangoValido_RetornaOkConDatos`: esperaba ingresos pagados de 50.000 y obtuvo 0. No se modificó el controlador ni el servicio de reportes en este alcance.
  - `AccesoSeguridadControllerTests.ScriptsUsuariosPrueba_UsanLaContrasenaCompartidaSolicitada`: no encontró `Database` desde el directorio de trabajo/salida temporal. Los scripts existen en el repositorio; la ejecución aislada ubicó los ensamblados fuera de él.
- Se excluyeron las tres pruebas de integración que usan SQL Server o SMTP para evitar conectar a esos servicios.
- La demo se recorrió en una página de validación local, incluyendo el conflicto de agenda, cita, preparación, odontograma FDI, pago ficticio COP, reportes, soporte y reinicio. Se comprobó el diseño en 1920×1080, 1366×768, 768×1024 y 390×844.

El host MVC no se inició porque su arranque intenta conectarse a SQL Server. No se modificó ninguna base de datos, no se enviaron correos, no se ejecutó Docker y no se desplegó la aplicación. La validación local de la interfaz no sustituye una prueba integrada de `/demo` dentro del host MVC.
