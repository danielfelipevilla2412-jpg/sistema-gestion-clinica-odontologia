# Informe final de preentrega — SmileTrack

**Corte de auditoría:** 30 de noviembre de 2026  
**Alcance:** revisión estática, compilación y pruebas automatizadas. No se usó Git/GitHub, no se cambió producción ni se ejecutaron operaciones contra bases de datos.

## A. Resumen ejecutivo

La solución compila en Release y la suite automatizada terminó con **652 pruebas aprobadas, 0 fallidas y 12 omitidas**. Se corrigieron los tres hallazgos MEDIUM de seguridad de esta revisión y se añadió cobertura dirigida. También se corrigió una dependencia transitiva vulnerable fijando `System.Security.Cryptography.Pkcs` en `8.0.2`; el escaneo posterior de NuGet no encontró paquetes vulnerables.

La preentrega **no certifica los flujos de extremo a extremo**: no se pudo identificar que la base de datos configurada fuera aislada, Docker no tenía un daemon disponible y no se realizaron sesiones autenticadas ni pruebas visuales. La revisión estática encontró tres problemas MEDIUM de acceso a reportes y archivos sensibles; ya se aplicaron correcciones y pruebas de regresión. La aplicación sigue apuntando a .NET 9, fuera de soporte.

**Veredicto:** apta únicamente para demostración controlada con datos ficticios y entorno aislado. **No se recomienda producción ni el uso de datos clínicos reales** hasta validar los permisos y el almacenamiento heredado en el despliegue real, recorrer los cinco roles y planificar el cambio a un runtime soportado.

## B. Alcance y método

- Inspección estática de controladores, servicios, vistas, JavaScript, configuración de despliegue y scripts SQL.
- Compilación Release y suite completa con VSTest/xUnit.
- Escaneo de paquetes vulnerables y verificación sintáctica de los archivos JavaScript.
- Sin inicio de sesión por rol, pruebas E2E, cambios de datos, conexión deliberada a SQL ni modificación del entorno de producción.
- Las conclusiones de seguridad son de revisión estática; no se reprodujeron vulnerabilidades ni se accedió a archivos o datos de terceros.

## C. Matriz de 20 módulos

| # | Módulo | Evidencia revisada | Estado y límite |
|---|---|---|---|
| 1 | Autenticación y acceso | Controladores, políticas y pruebas automatizadas de autorización | Revisado estáticamente; no se recorrió el inicio de sesión en navegador. |
| 2 | Usuarios | Controladores y servicios de gestión; pruebas unitarias relacionadas | Cobertura de código/pruebas; CRUD real no ejecutado. |
| 3 | Roles y permisos | Restricciones de rol en controladores y pruebas disponibles | No se validó una matriz de permisos con cuentas de los cinco roles. |
| 4 | Profesionales | Gestión, agenda y validaciones API | No se ejecutó el flujo autenticado de extremo a extremo. |
| 5 | Pacientes | Gestión y adjuntos clínicos; pruebas relacionadas | Adjuntos privados fuera de `wwwroot`; acceso profesional verificado antes de leer, reemplazar o eliminar. |
| 6 | Citas | Servicios y API de citas; pruebas unitarias y de validación | No se ejecutaron cambios sobre una base de datos. |
| 7 | Solicitud de citas | Flujos web/móvil y validación de solicitudes | Inspección y pruebas automatizadas; sin recorrido de navegador. |
| 8 | Agenda y disponibilidad | Servicios de agenda y reglas de disponibilidad | No se verificaron conflictos en una instancia SQL aislada. |
| 9 | Recordatorios | Servicios y pruebas de recordatorios | Las pruebas SQL Server correspondientes fueron omitidas por requerir habilitación y base desechable. |
| 10 | Historia clínica | Servicios, vistas y acciones de historial | No se finalizó una consulta con usuario autenticado. |
| 11 | Odontograma | Mapeo FDI, vista 2D y visor 3D | Revisión de código; no se validó visualmente el mapeo ni el tooltip en navegador. |
| 12 | Atención y finalización | Acciones de cita y persistencia de consulta | Hay pruebas de autorización de API; no se verificó el recorrido completo de atención desde la agenda. |
| 13 | Servicios clínicos | Modelos y vistas de detalle de cita | No se contrastaron servicios contra datos de una base activa aislada. |
| 14 | Consultorios y recursos | Controladores y validaciones disponibles | Revisión de código y pruebas automatizadas, sin operación con datos. |
| 15 | Facturación y pagos | Servicios/controladores y pruebas relacionadas | No se procesaron pagos ni se verificó una integración real. |
| 16 | Reportes | `ReportesController` y acciones de exportación/descarga | Las acciones globales de reporte ahora requieren el rol Administrador. |
| 17 | PQR y evidencias | `PqrController` y almacenamiento de adjuntos | Evidencias nuevas fuera de `wwwroot`; descarga autenticada y limitada al propietario o Administrador. |
| 18 | Ayuda y soporte | Controladores y almacenamiento revisados estáticamente | Sin bypass confirmado en los handlers inspeccionados; sin pruebas autenticadas. |
| 19 | Perfiles | Controladores y servicios de perfiles | Sin recorrido por rol en navegador. |
| 20 | Configuración y despliegue | `Program.cs`, Compose, `AppDbContext` y script SQL principal | Configuración estática revisada; infraestructura y esquema activo no verificados. |

### Flujos de cita y atención

| Flujo | Evidencia disponible | Qué falta para declararlo probado |
|---|---|---|
| Solicitar/agendar una cita | Pruebas unitarias y de validación de API | Alta y lectura contra SQL de pruebas desechable; recorrido por interfaz. |
| Consultar agenda y disponibilidad | Reglas y servicios inspeccionados | Validación de concurrencia y conflictos en entorno aislado. |
| Iniciar atención | Acciones y autorización de API revisadas | Sesión de profesional desde la agenda y comprobación de estado persistido. |
| Registrar diagnóstico/odontograma | Mapeo y persistencia inspeccionados | Interacción visual completa, persistencia y recarga del registro. |
| Finalizar consulta y marcar atendida | Pruebas de autorización relacionadas y código del flujo | Ejecutar desde interfaz y verificar estado, historial y servicio asociado en SQL desechable. |
| Cancelar/reprogramar | Rutas y transiciones revisadas estáticamente | Confirmar cada transición y sus efectos en agenda/recordatorios con datos de prueba. |
| Mostrar servicios en el detalle | Vistas y modelos inspeccionados | Verificar registros reales de cita-servicio en base aislada. |

## D. Matriz de roles

| Rol | Autenticación y permisos | Flujos de negocio | Estado |
|---|---|---|---|
| Administrador | Revisados estáticamente | No se ejecutaron operaciones | No verificado en UI/E2E |
| Recepcionista | Revisados estáticamente | No se creó ni modificó una cita en entorno aislado | No verificado en UI/E2E |
| Profesional | Autorización de una acción de cita cubierta por pruebas unitarias | Atención, historial y finalización no recorridos en navegador | Parcial: prueba de código, no E2E |
| Auxiliar | Revisados estáticamente | No se ejecutaron operaciones | No verificado en UI/E2E |
| Paciente | Revisados estáticamente | Solicitud, consulta y cancelación no recorridas con sesión | No verificado en UI/E2E |

No se declara ningún rol validado integralmente. El HTTP 200 del health check local no demuestra que la base sea de pruebas ni habilita operaciones sobre ella.

## E. Hallazgos priorizados (estado encontrado antes de corregir)

Los identificadores `AUD-001` a `AUD-011` mencionados como referencia no se encontraron en el texto del repositorio, así que los hallazgos siguientes se numeran localmente. Las líneas de la tabla corresponden al código revisado antes de la remediación.

| # | Severity | File | Lines | Vulnerability | Confidence |
|---|----------|------|-------|---------------|------------|
| 1 | 🟡 MEDIUM | `Controllers/PqrController.cs`; `Controllers/GestionPacientesController.cs`; `Program.cs` | 264–282; 1318–1324, 1369; 1070–1110 | Evidencias PQR y adjuntos de pacientes se guardan bajo `wwwroot`; las rutas estáticas pueden exponerlos sin autorización. | 9/10 |
| 2 | 🟡 MEDIUM | `Controllers/ReportesController.cs` | 17, 27–30, 559–704 | Acciones autenticadas de reportes, exportación y descarga no restringen adecuadamente el rol ni la propiedad; incluye exportación global. | 9/10 |
| 3 | 🟡 MEDIUM | `Controllers/GestionPacientesController.cs` | 1281–1284, 1294–1340, 1380–1408 | Un profesional puede reemplazar o borrar adjuntos usando el identificador de un paciente sin comprobar acceso a ese paciente. | 8/10 |

**Correcciones aplicadas y pendientes**

1. Almacenar adjuntos sensibles fuera de `wwwroot` y servirlos mediante endpoints autenticados con comprobación de acceso al paciente/PQR. Preparar una migración compatible con archivos ya guardados.
2. Definir los roles autorizados para cada acción de reportes y limitar exportaciones/descargas al alcance permitido.
3. Aplicar a las operaciones de reemplazo y eliminación de adjuntos la misma verificación de acceso del profesional que se usa en los handlers de documentos clínicos.

**Remediación aplicada:** el punto 1 guarda las nuevas evidencias y adjuntos bajo `App_Data/private-uploads`, bloquea las rutas estáticas heredadas y entrega los archivos por endpoints autenticados; los Compose incluyen un volumen persistente para esa carpeta. El punto 2 limita las acciones globales a Administrador. El punto 3 verifica el acceso del profesional al paciente antes de servir, reemplazar o eliminar el adjunto. Las rutas heredadas de la base se resuelven desde los endpoints autorizados para que los archivos existentes continúen accesibles sin exponer la ruta pública antigua.

La configuración del proxy/CDN productivo no está disponible en este entorno. Antes de desplegar, confirmar que ningún componente externo sirve directamente los archivos antiguos de `wwwroot/uploads/pacientes` o `wwwroot/uploads/pqr`; si existe ese acceso estático externo, mover esos archivos al volumen privado durante la publicación. No hay un hallazgo P0 o P1 de código confirmado por la revisión de seguridad.

## F. Pruebas y verificaciones

| Verificación | Resultado |
|---|---|
| Compilación Release | Correcta; 0 advertencias y 0 errores. |
| Suite completa | 664 totales: 652 aprobadas, 0 fallidas, 12 omitidas. |
| Pruebas omitidas | 11 pruebas SQL Server requieren habilitación explícita y una base desechable; 1 prueba SMTP requiere opt-in para enviar correo. No se ejecutaron para evitar efectos externos o sobre una base no identificada. |
| Pruebas dirigidas | 67 aprobadas en las tres clases afectadas; incluyen casos nuevos de almacenamiento/descarga privada, propiedad PQR, autorización profesional de adjuntos y roles de reportes. |
| Reporte de pruebas | `TestResults/Preentrega-20261130/INFORME_FINAL_PREENTREGA.trx`; comprobado: 664 totales, 652 aprobadas, 0 fallidas y 12 `NotExecuted`. |
| JavaScript | `node --check` pasó en los 85 archivos revisados. |
| Paquetes NuGet | Antes: `System.Security.Cryptography.Pkcs 8.0.1` presentaba avisos de seguridad. Después de fijar `8.0.2`: el escaneo no encontró paquetes vulnerables. |
| Esquema SQL | Comparación estática: 50 nombres de tabla mapeados en `Data/AppDbContext.cs` aparecen en el script SQL principal; el script también declara 7 tablas adicionales sin mapeo directo. No se comparó con una base activa. |
| Migraciones de EF | No se encontraron llamadas a `EnsureCreated`/`Migrate` en los puntos inspeccionados ni migraciones EF identificadas. |
| Recursos externos | CDN de Sketchfab y Google Fonts respondieron HTTP 200 durante la comprobación; el visor 3D no se cargó visualmente. |
| Pruebas visuales/responsive | No realizadas; no hay evidencia de consola del navegador ni de capturas a distintos tamaños. |
| Compose | Los tres archivos Compose se validaron con `docker compose config -q` y valores de entorno ficticios, sin iniciar servicios. |

## G. Infraestructura y límites

- SDK disponible: .NET `11.0.100`; la aplicación tiene como destino `net9.0`.
- .NET 9 terminó soporte el 10 de noviembre de 2026. El runtime 9.0.8 instalado no acredita que el entorno esté al nivel de parche vigente. Se recomienda planificar la migración a una versión soportada (por ejemplo, .NET 10 LTS) y validar despliegue y dependencias; no se cambió el framework en esta auditoría.
- Docker Desktop no tenía daemon activo. No se levantaron contenedores ni se verificaron los volúmenes efectivos.
- No había un servicio SQL Server local ni un listener local en el puerto 1433.
- Una aplicación local respondió HTTP 200 en `/health`; como el destino de base de datos no quedó identificado como aislado, no se usó para pruebas que escribieran datos.
- El script SQL se revisó estáticamente; el esquema de la base desplegada, respaldos externos al repositorio, TLS/proxy y versión realmente desplegada quedan sin validar.
- No se identificó en la raíz una carpeta local de la guía de estudio indicada en el índice proporcionado; no se modificó ni se verificó el contenido de documentos no presentes.
- No se consultó ni modificó el repositorio remoto o el historial de Git.

## H. Cambios realizados durante la preentrega

- Se fijó `System.Security.Cryptography.Pkcs` en `8.0.2` en `SmileTrack_MVC.csproj` para retirar la dependencia vulnerable detectada.
- Se protegieron reportes globales con autorización de Administrador.
- Se movieron nuevas cargas de pacientes y evidencias PQR a almacenamiento privado persistente; se añadieron descargas autorizadas y bloqueo de rutas estáticas antiguas.
- Se restringieron las operaciones profesionales sobre adjuntos a pacientes asignados o vinculados por cita.
- Se añadieron pruebas de regresión para almacenamiento privado, propiedad de PQR, acceso del profesional y restricciones de reportes.
- Se generó el TRX actualizado en `TestResults/Preentrega-20261130/INFORME_FINAL_PREENTREGA.trx`.
- Las correcciones funcionales previas de este ciclo y sus pruebas están en los archivos de citas, historial clínico, buscador, navegación y gestión de profesionales; se validaron junto con la suite completa descrita arriba.
- No se modificaron datos, esquema activo, configuración de producción ni almacenamiento de usuarios.

## I. Guion de demostración segura

Usar únicamente una instancia local o de pruebas identificada expresamente como aislada y datos ficticios.

1. Iniciar sesión con cuentas de prueba para cada rol y mostrar solo las secciones autorizadas; no usar cuentas ni pacientes reales.
2. Como paciente ficticio, solicitar una cita; como recepción, revisar la agenda y mostrar la cita asignada.
3. Como profesional de prueba, abrir la cita, iniciar la atención y registrar información clínica de ejemplo.
4. Mostrar el odontograma con un diente de prueba, guardar el diagnóstico y recargar para comprobar persistencia.
5. Finalizar la atención y comprobar en pantalla el estado atendido, el historial y el servicio asociado.
6. Mostrar cancelación/reprogramación solo con citas ficticias y confirmar el estado resultante.
7. Probar descargas solo con cuentas autorizadas y adjuntos ficticios; mostrar reportes globales únicamente con una cuenta Administrador de prueba.

Este guion es una propuesta de recorrido; **no afirma que esos pasos se hayan ejecutado**.

## J. Veredicto y condiciones de salida

**Apto con limitaciones documentadas solo para demostración controlada con datos ficticios. No apto para producción con datos clínicos reales en el estado auditado.**

Condiciones mínimas antes de producción:

1. Migrar a un runtime .NET con soporte vigente y volver a compilar/probar.
2. Ejecutar los 11 tests SQL Server contra una base desechable y el test SMTP solo con destino de captura controlado.
3. Confirmar con infraestructura el destino SQL, esquema, persistencia de archivos, respaldos, proxy/TLS, que el CDN/proxy no exponga rutas estáticas heredadas y la configuración efectiva del despliegue.
4. Ejecutar recorridos autenticados de los cinco roles, pruebas de UI responsive y verificación de consola del navegador; registrar evidencias sin datos personales.
