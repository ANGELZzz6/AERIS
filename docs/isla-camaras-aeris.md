# Isla de cámaras de AERIS: estado y propuesta local

## Objetivo

Incorporar a AERIS una isla `camaras` para visualizar desde el escritorio, en la red local, el DVR Dahua **DHI-HCVR4108HS-S3**. La intención del usuario es dejar de usar SmartPSS Lite para la visualización cotidiana. Esta fase es solo LAN; acceso remoto, P2P, VPN y reproducción/exportación de grabaciones quedan fuera del alcance inicial.

## Estado actual de AERIS (revisado en el repositorio)

- Aplicación Windows de escritorio en **WPF/.NET 8**, ejecutada principalmente desde bandeja.
- Las ventanas `IslandWindow` representan islas especiales y de archivos. `IslandCoordinator` crea, actualiza y elimina ventanas a partir de la configuración.
- Tipos especiales actualmente validados/renderizados: `musica`, `reloj`, `sistema`, `notas`, `nihilnox`; aún no existe `camaras` ni cliente RTSP.
- La configuración JSON está en `%APPDATA%\IslasEscritorio\config.json`; `AppConfig`/`IslandConfig`, `ConfigValidator`, `SettingsWindow` y `IslandWindow` implementan su modelo, edición y renderizado.
- Ya existe preferencia global **Iniciar automáticamente con Windows** (`GlobalConfig.IniciarConWindows`) y registro HKCU Run mediante `StartupRegistration`. Eso inicia AERIS después del inicio de sesión; no equivale a arrancar antes de que Windows inicie sesión.
- Las islas pueden presentarse por borde, siempre visibles o flotantes. Las ventanas actuales no tienen subsistema de video.

## DVR verificado

La ficha oficial de la familia **DHI-HCVR4104/08/16HS-S3** indica que el modelo 4108 es de 8 canales y declara RTSP, P2P, ONVIF 2.42 y compatibilidad CGI. La ficha también indica H.264 y caudal de substream bajo para los modelos de 8/16 canales (CIF/QCIF hasta 7 fps según el modo indicado). La disponibilidad exacta depende de firmware y configuración del equipo.

El formato Dahua RTSP documentado en manuales del fabricante es:

```text
rtsp://USUARIO:CLAVE@IP_LOCAL:554/cam/realmonitor?channel=1&subtype=1
```

`channel` empieza en 1; `subtype=0` pide flujo principal y `subtype=1` subflujo. Para una cuadrícula inicial se recomienda probar el subflujo, porque reduce carga de red y decodificación. Confirmar ruta, autenticación y códec con firmware real antes de dar la integración por lista.

## Diseño propuesto

### Primera entrega funcional

1. Agregar tipo `camaras` al enum/validación lógica actual y a los selectores de creación/edición de islas.
2. Extender la configuración persistente con una sección propia para DVR y canales: host/IP local, puerto RTSP (554 por defecto), puerto de gestión si se requiere, canales habilitados y nombre visible, flujo (substream por defecto), y política de reconexión. Mantener compatibilidad con los JSON previos mediante valores por defecto.
3. Crear un formulario en Ajustes → Cámaras para IP/puerto/usuario/contraseña, probar conexión, mostrar estado, y seleccionar canales. Guardar el secreto protegido con Windows DPAPI (CurrentUser) y no en claro ni en URLs/logs.
4. Implementar cliente RTSP y decodificación H.264 embebidos en la vista WPF. Elegir y fijar una biblioteca con licencia compatible tras revisar distribución y requisitos del proyecto; no reproducir video dentro de `IslandWindow` mediante polling de imágenes.
5. Agregar `CameraHost` al XAML y un controlador de ciclo de vida: iniciar streams cuando la isla visible/activa, detener al cerrarla o al cerrar AERIS, limitar canales activos y liberar decodificadores correctamente.
6. Primera UI: selector de canal y cuadrícula 1/4/8, rótulo por cámara y estados claros (conectando, en vivo, sin señal/error de autenticación). Persistir la isla como cualquier otra especial. No cambiar la grabación del DVR.
7. Reutilizar `IniciarConWindows` de AERIS para iniciar el proceso al iniciar sesión. Añadir una opción separada para que la isla de cámaras quede persistente/abierta al lanzar AERIS, si se desea. La conexión local debería reconectar al estar disponible la LAN/DVR.

### Acceso estrictamente local

El primer release solo debe aceptar una IP/dominio resoluble dentro de la LAN (sin P2P, relay ni exposición WAN) y conectar al RTSP del DVR. Para que la IP no cambie, reservar una IP en el router o configurar una asignación DHCP fija. No se requiere modificar puertos del router.

## Límites y decisiones pendientes de implementación

- El soporte documental de RTSP/CGI/ONVIF hace viable la integración, pero no prueba qué streams o perfiles negocia el firmware instalado. Probar con el DVR en la LAN.
- CGI/ONVIF no son necesarios para la primera vista en vivo. CGI/ONVIF pueden evaluarse más adelante para listar canales/nombres o alarmas; el alcance y autenticación disponibles deben validarse en firmware.
- RTSP es video en vivo, no la interfaz completa de SmartPSS Lite. La reproducción/búsqueda de grabaciones, control PTZ, audio, eventos, configuración de DVR y P2P requerirían fases adicionales y posiblemente NetSDK.
- Diferenciar desconexión de red, stream no disponible y credenciales incorrectas sin filtrar la contraseña en registros.
- No dar acceso directo desde Internet ni hacer port forwarding para el DVR. Si después se necesita acceso remoto, diseñar una fase separada con VPN y revisión de seguridad.

## Criterios de aceptación de la fase LAN

- Crear/editar/eliminar una isla `camaras` sin afectar islas existentes ni perder configuración previa.
- Guardar y volver a cargar dirección, puerto, canales y preferencias; contraseña protegida por usuario de Windows.
- Mostrar al menos un canal en vivo del HCVR4108HS-S3 desde la misma LAN, probar subflujo y reconectar tras reiniciar el DVR o cortar momentáneamente la red.
- Detener/liberar el stream al ocultar/cerrar la isla y al salir de AERIS.
- Iniciar AERIS tras iniciar sesión cuando la preferencia existente esté habilitada, y opcionalmente abrir la isla según preferencia explícita.
- Mantener clara la diferencia entre ver en vivo y buscar/reproducir grabaciones.

## Referencias

- [Dahua, ficha oficial Lite Series HCVR4104/08/16HS-S3](https://www.dahuasecurity.com/asset/upload/download/DHI-HCVR4104_4108_4116HS-S3_Datasheet_201705051.pdf): red, RTSP, P2P, ONVIF 2.42, CGI, codificación y canales.
- [Dahua, manual de DVR HDCVI](https://www.dahuasecurity.com/asset/upload/product/20180525/Dahua-HDCVI-DVR-Users-Manual-V2_3_4-30.pdf): familia HCVR y funciones de grabación/reproducción.
- [Dahua, manual de formato RTSP](https://materialfile.dahuasecurity.com/uploads/cpq/DOR/PUM0001818/202504/Dahua_Network_Camera_Web_3.0_Operation_Manual_V2.1.8.pdf): plantilla `cam/realmonitor`, canal y subtype. Es documentación de interfaz Web 3.0 del fabricante; confirmar los mismos parámetros en DVR/firmware.
- [Microsoft, configurar aplicaciones de inicio](https://support.microsoft.com/en-us/windows/experience/startup-boot/configure-startup-applications-in-windows): contexto de inicio de aplicación tras iniciar sesión. AERIS ya administra su propia entrada de inicio.
