# DynamiCloud — Especificación de software

![Icono de DynamiCloud](../assets/branding/icon.svg)

**Estado:** propuesta de desarrollo · **Primera versión pública:** v0.1.0 · **Licencia propuesta:** MIT

## 1. Descripción y objetivos

DynamiCloud es una aplicación de escritorio open source para Windows, inspirada en Dynamic Island de Apple. Centraliza actividades multimedia, eventos del sistema y controles rápidos en una barra flotante que cambia de tamaño de manera fluida. Busca ser una extensión natural del escritorio, ligera, privada, modular y personalizable.

- Integración nativa con Windows 10 y 11 en versiones compatibles con el runtime elegido.
- Funcionamiento local sin servidor remoto obligatorio ni base de datos.
- Compatibilidad multimedia independiente de la plataforma.
- Instalación, desinstalación y actualización integradas desde v0.1.0.
- Extensibilidad para futuras contribuciones de la comunidad.

## 2. Identidad visual

El fondo de la isla será negro absoluto `#000000`, opaco al 100%, sin degradados, sombras ni contornos por defecto. La transparencia solo se aplica al exterior de la silueta. En WPF el color ARGB será `#FF000000`. En OLED puede apagar los píxeles negros; en LCD el resultado depende del panel.

| Color | HEX | Uso |
|---|---|---|
| Negro absoluto | #000000 | Fondo obligatorio |
| Negro secundario | #0A0A0A | Paneles secundarios |
| Carbón | #171717 | Controles hover |
| Gris oscuro | #262626 | Progreso y separadores |
| Gris neutro | #8A8A8A | Texto secundario |
| Blanco | #FFFFFF | Texto e iconos |
| Verde | #30D158 | Estados positivos |
| Azul | #0A84FF | Información |
| Rojo | #FF453A | Alertas |
| Naranja | #FF9F0A | Temporizadores |

Tipografía Segoe UI Variable (con alternativa Segoe UI), iconos SVG, espaciado de 8/12/16/24 DIP y esquinas adaptativas. Los acentos pueden identificar servicios, pero nunca reemplazar el fondo negro.

## 3. Estados y comportamiento

| Estado | Dimensiones iniciales (DIP) | Comportamiento |
|---|---|---|
| Idle | 130 × 30 | Isla mínima |
| Active | 220 × 36 | Actividad persistente |
| Expanded | 340 × 160 o adaptativo | Controles detallados |
| Temporary | 280 × 42 | Evento temporal |
| Split | Variable × 36 | Dos actividades simultáneas |
| Alert | 280 × 48 | Evento prioritario |
| Hidden | — | Oculta por preferencias o pantalla completa |

Posición inicial superior central, margen de 8 DIP. Futuras posiciones: esquinas, inferior central y laterales. Al expandirse mantiene el anclaje; al finalizar un evento recupera la actividad persistente válida. No roba el foco al mostrar eventos; solo la superficie interactiva captura clics. Gestionar DPI, cambios de monitor y áreas de trabajo.

### Animaciones

Interpolar ancho, alto, posición y radio de esquinas desde el estado visual actual, incluso al interrumpir una transición. Mostrar contenido mediante cambios de opacidad sin afectar el negro del fondo. Duraciones propuestas: expansión 400 ms, contracción 350 ms, actividad 300 ms, notificación 250–300 ms, hover 150 ms. Objetivo base 60 FPS, frecuencias mayores sujetas a medición. Modo movimiento reducido y suspensión de animaciones invisibles.

## 4. Requisitos funcionales

| ID | Función |
|---|---|
| RF-01 | Motor multimedia universal: metadatos, controles y sesiones múltiples |
| RF-02 | Notificaciones compatibles de Windows, con autorización |
| RF-03 | Batería, cargador y alertas energéticas; ocultar si no hay batería |
| RF-04 | Volumen general, silencio y dispositivo de salida |
| RF-05 | Reloj, cronómetro y temporizadores |
| RF-06 | CPU, GPU, RAM, VRAM, temperaturas, disco y red según disponibilidad |
| RF-07 | Descargas y transferencias mediante integraciones compatibles |
| RF-08 | Calendario y recordatorios opcionales |
| RF-09 | Conexión de dispositivos USB y Bluetooth compatibles |
| RF-10 | Posición y tamaño configurables |
| RF-11 | Inicio automático opcional |
| RF-12 | Múltiples monitores |
| RF-13 | Ocultamiento en pantalla completa |
| RF-14 | Activación y desactivación de módulos |
| RF-15 | Atajos globales |
| RF-16 | Bandeja del sistema |
| RF-17 | SDK de extensiones |
| RF-18 | Importación y exportación de configuración |
| RF-19 | Prioridades y eventos simultáneos |
| RF-20 | Modo no molestar |
| RF-21 | Detección, descarga, verificación e instalación de actualizaciones |
| RF-22 | Instalador Windows y desinstalador registrados |

## 5. Motor multimedia universal

No depender de APIs particulares de streaming. Trabajar con sesiones multimedia normalizadas. Probar Spotify (web y escritorio), YouTube Music, YouTube, Apple Music, Amazon Music, Tidal, Deezer, SoundCloud, Netflix, Twitch, Disney+, Crunchyroll, VLC, Plex, Jellyfin y Media Player, entre otros. Son candidatos de compatibilidad, no garantías: cada aplicación y navegador expone capacidades diferentes.

### Proveedores

1. `WindowsMediaProvider`: GSMTC (`GlobalSystemMediaTransportControlsSessionManager`) como fuente principal desde v0.1.0. Detectar sesiones, cambios de reproducción, metadatos y línea temporal. No solicitar credenciales de streaming.
2. `BrowserMediaProvider`: extensión opcional DynamiCloud Connect, futura, para Chrome/Edge/Firefox según compatibilidad. Media Session API, HTMLMediaElement y Native Messaging; permisos por sitio, procesamiento local y sin historial de navegación. No intentar eludir DRM ni restricciones del reproductor.
3. `CustomMediaProvider`: contrato futuro para proveedores adicionales.

```mermaid
flowchart TD
    A[Aplicaciones nativas] --> W[Windows GSMTC]
    B[Servicios web] --> W
    B --> E[Extension opcional]
    W --> U[Universal Media Engine]
    E --> U
    U --> S[Session Manager]
    S --> P[Priority Manager]
    P --> V[DynamiCloud UI]
```

### Modelo y capacidades

Cada sesión tendrá identificador estable durante su vida útil, proveedor, aplicación origen, plataforma si se conoce, título, artista/canal, miniatura, tipo de contenido, estado, duración y posición opcionales, última actualización y capacidades. Mostrar solo acciones soportadas: play/pause, anterior/siguiente, búsqueda temporal, adelantar/retroceder. No inventar metadatos ni identificar un sitio únicamente por el nombre del navegador. Si no hay miniatura, usar un icono genérico. Si no hay duración fiable, omitir progreso; indicar LIVE solo cuando exista evidencia.

Selección automática siguiendo la sesión actual del sistema, manual y fijada. Gestionar sesiones simultáneas desde v0.1.0 en forma básica; ampliar posteriormente. Deduplicar cuando exista correspondencia confiable entre proveedores, sin fusionar sesiones solo por título. Cache limitada de portadas, suscripciones a eventos y actualización de progreso únicamente cuando sea visible. Core Audio para volumen por aplicación (no necesariamente por pestaña).

### Criterios de aceptación multimedia

- Detectar aparición, cambio y cierre de sesiones compatibles.
- Controlar Spotify, YouTube Music y YouTube en entornos de prueba compatibles; documentar navegador, versión y limitaciones.
- Permitir cambiar entre sesiones sin controlar la equivocada.
- Adaptar la UI a música, vídeo, directo y archivos locales.
- No requerir cuentas adicionales para GSMTC; funcionar offline con medios locales.
- Manejar sesiones sin metadatos, permisos o controles sin bloquear la aplicación.

## 6. Stack y arquitectura

| Componente | Propuesta |
|---|---|
| Lenguaje/runtime | C# / .NET 10 LTS |
| UI | WPF / XAML |
| Presentación | MVVM / CommunityToolkit.Mvvm |
| Integración | Win32, WinRT, P/Invoke |
| DI | Microsoft.Extensions.DependencyInjection |
| Eventos | Event Bus interno tipado |
| Configuración | System.Text.Json |
| Logs | Serilog, locales y rotativos |
| Hardware | LibreHardwareMonitor, opcional |
| Tests | xUnit |
| CI/CD | GitHub Actions / GitHub Releases |
| Instalador y actualizador | Velopack como candidato preferente; validar mediante prototipo |
| Licencia | MIT, revisando licencias de dependencias |

WPF se propone por su integración con ventanas de escritorio y menor complejidad que introducir un navegador embebido. Validar rendimiento de ventanas transparentes, escalado y versiones de Windows soportadas antes de publicar.

```mermaid
flowchart TD
    UI[WPF Views] --> VM[ViewModels]
    VM --> APP[Application / Use Cases]
    APP --> CORE[Core / Contracts / State]
    MOD[Modules] --> CORE
    INF[Infrastructure] --> CORE
    MOD --> INF
    INF --> OS[Windows APIs]
    INF --> REL[Release metadata / GitHub]
```

Core no depende de WPF ni de proveedores concretos. App compone dependencias. Módulos publican eventos y se pueden detener individualmente. Evitar referencias circulares.

### Componentes

`EventBus`, `StateManager`, `PriorityManager`, `ActivityManager`, `ModuleManager`, `AnimationEngine`, `LayoutManager`, `SettingsManager`, `DisplayManager`, `UpdateManager` y futuros `PluginManager`/SDK. Los errores de un módulo deben manejarse sin cerrar la UI.

```csharp
public interface IDynamiCloudModule
{
    string Id { get; }
    string Name { get; }
    Task InitializeAsync(CancellationToken ct);
    Task StartAsync(CancellationToken ct);
    Task StopAsync(CancellationToken ct);
}

public record DynamiCloudEvent(
    Guid Id, string ModuleId, string EventType,
    int Priority, bool IsPersistent, TimeSpan? Duration,
    DateTimeOffset Timestamp, object? Payload);
```

En implementación preferir payloads tipados y cancelación de tareas/suscripciones al detener módulos.

## 7. Eventos y prioridades

| Evento | Prioridad | Duración propuesta |
|---|---:|---|
| Batería crítica | 100 | Hasta resolverse |
| Alarma | 90 | Hasta descartar |
| Notificación | 80 | 5 s |
| Cargador | 70 | 3 s |
| Dispositivo conectado | 65 | 3 s |
| Volumen | 60 | 2 s |
| Actualización disponible | 55 | 5 s y estado en configuración |
| Temporizador | 50 | Persistente |
| Multimedia | 40 | Persistente |
| Monitor | 20 | Persistente |
| Reloj | 10 | Persistente |
| Idle | 0 | Indefinida |

Flujo: evento del SO → módulo → EventBus → PriorityManager → StateManager → ViewModel → AnimationEngine. Agrupar eventos repetitivos, expirar eventos temporales, conservar actividades persistentes válidas y aplicar modo no molestar. Actualizaciones no deben interrumpir alarmas ni reiniciar la aplicación sin permiso.

## 8. Integraciones Windows

| Función | API propuesta |
|---|---|
| Multimedia | GSMTC |
| Notificaciones | UserNotificationListener (validar permisos y empaquetado) |
| Audio | Core Audio / IAudioEndpointVolume |
| Energía | GetSystemPowerStatus / WM_POWERBROADCAST |
| CPU/RAM | Performance Counters u otras APIs de sistema |
| GPU/sensores | LibreHardwareMonitor y adaptadores compatibles |
| USB | WM_DEVICECHANGE |
| Bluetooth | Windows.Devices.Bluetooth |
| Red | NetworkInformation |
| Ventanas | Win32 / GetForegroundWindow |
| Monitores | MonitorFromWindow / GetMonitorInfo |
| Atajos | RegisterHotKey |

Sin modificar kernel ni inyectar código en aplicaciones de terceros. Usar privilegios de usuario estándar para funciones básicas. Las integraciones avanzadas tienen limitaciones que deben validarse.

## 9. Instalación y distribución (obligatorio desde v0.1.0)

**Decisión:** v0.1.0 será la primera release instalable; v1.0.0 será la primera versión estable, no la primera que se pueda instalar. Se interpreta así la solicitud de adelantar la creación del instalador a la primera versión pública.

El producto distribuido oficialmente será una aplicación instalada, no un ZIP portable como modalidad principal. Las compilaciones locales seguirán disponibles para desarrollo. El instalador debe configurar los archivos, accesos y registro de desinstalación necesarios para el funcionamiento normal.

### Requisitos

- Instalador por usuario, sin administrador por defecto; arquitectura x64 inicialmente, ARM64 posteriormente si se valida.
- Publicación autocontenida de .NET para evitar exigir al usuario instalar el runtime por separado.
- Acceso desde menú Inicio, acceso de escritorio opcional y bandeja del sistema.
- Inicio automático opcional y desactivable; no activarlo sin consentimiento.
- Instancia única, cierre ordenado y recuperación segura tras fallos.
- Desinstalación desde Configuración de Windows; eliminar binarios, accesos e inicio automático. Ofrecer conservar o eliminar preferencias.
- Separar binarios administrados por instalador de datos persistentes en `%LOCALAPPDATA%/DynamiCloud/` (o subruta de datos que no colisione con la ruta del instalador).
- Conservar preferencias y migrar esquemas entre versiones.
- Firmar instalador y binarios para releases públicas cuando exista certificado; si no existe, indicar explícitamente estado de firma y posibles advertencias. Nunca pedir desactivar SmartScreen o antivirus.

Velopack es candidato para unificar instalación y actualizaciones. Validar soporte, licencia, empaquetado WPF y recuperación; si no cumple, evaluar MSIX u otro instalador con actualización segura. No mezclar dos mecanismos que compitan por gestionar los mismos archivos.

## 10. Módulo de actualizaciones (UpdateModule)

### Objetivo

Consultar releases oficiales, informar de versiones nuevas, descargar paquetes verificados y aplicar actualizaciones conservando configuración. Disponible desde v0.1.0. La primera release debe probar la actualización real mediante un paquete de prueba posterior, aunque todavía no exista una segunda release pública.

### Componentes

| Componente | Responsabilidad |
|---|---|
| UpdateModule | Ciclo de vida y eventos |
| UpdateManager | Orquestación y estado |
| ReleaseProvider | Consultar feed oficial de versiones |
| VersionService | Comparar SemVer y canal |
| PackageDownloader | Descarga cancelable con progreso |
| PackageVerifier | Validar autenticidad e integridad |
| UpdateInstaller | Delegar sustitución de binarios al mecanismo instalado |
| UpdateRecovery | Gestionar fallos y recuperación según soporte del instalador |
| UpdateViewModel | UI y comandos |

### Flujo

```mermaid
flowchart TD
    A[Buscar actualizacion] --> B{Version nueva compatible?}
    B -- No --> C[Actualizado]
    B -- Si --> D[Mostrar version y cambios]
    D --> E{Usuario autoriza?}
    E -- No --> F[Posponer]
    E -- Si --> G[Descargar paquete]
    G --> H{Verificacion correcta?}
    H -- No --> I[Rechazar y conservar version]
    H -- Si --> J[Preparar instalacion]
    J --> K[Confirmar cierre y guardar datos]
    K --> L[Instalador aplica actualizacion]
    L --> M[Reabrir y validar arranque]
    M --> N{Correcto?}
    N -- Si --> O[Actualizado]
    N -- No --> P[Recuperar o indicar reparacion segura]
```

### Política de actualizaciones

- Buscar al iniciar con retraso y como máximo una vez cada 24 h por defecto; botón manual y opción de desactivar comprobaciones automáticas.
- Canal estable por defecto; canal preview opcional posterior. Comparar SemVer correctamente y no instalar versiones incompatibles ni degradar automáticamente.
- Descargar únicamente desde origen oficial configurado y HTTPS; validar manifiesto o paquete mediante firma confiable con clave pública anclada o mecanismo equivalente del actualizador, además de integridad SHA-256. Un hash sin autenticación no basta.
- No ejecutar archivos de URLs arbitrarias ni comandos recibidos del feed. Proteger contra paquetes manipulados, rutas inesperadas y manifiestos inválidos.
- Mostrar versión, notas, tamaño si se conoce y progreso. Permitir cancelar descarga o posponer. No cerrar ni reiniciar sin confirmación.
- En fallo de red mantener funcionalidad local; aplicar backoff y no insistir con notificaciones repetidas.
- Aplicar actualización con proceso auxiliar del instalador, nunca sobrescribir binarios activos desde el módulo. Validar espacio libre, instalación existente y permisos.
- Mantener configuración compatible, respaldarla antes de migraciones y probar recuperación. Si el actualizador no admite rollback automático fiable, documentar recuperación mediante reinstalación oficial; no prometer rollback no implementado.

### Estados de actualización

`Idle → Checking → UpToDate / Available → Downloading → Verifying → ReadyToInstall → Installing → Completed / Failed`. `Deferred` permite posponer y `Cancelled` cancelar antes de la fase de instalación. Durante instalación usar los mecanismos seguros del instalador; no forzar cancelación en mitad del reemplazo.

### UI de actualizaciones

Mantener fondo #000000 y acento azul. Barra compacta: icono de descarga, «Nueva versión disponible». Expandida: versión actual/nueva, notas, botón Descargar/Instalar y Más tarde. Durante descarga mostrar porcentaje si existe tamaño fiable; de lo contrario, indicador indeterminado. Configuración > Updates muestra estado, última comprobación y errores recuperables. Notificar éxito tras reabrir.

### Criterios de aceptación

- Detectar versión superior compatible; ignorar versiones iguales y anteriores.
- Actualizar una instalación v0.1.0 de prueba a una compilación posterior sin perder preferencias.
- Rechazar paquetes alterados y firmas no confiables.
- Mantener funcionamiento offline y después de una descarga fallida o cancelada.
- Evitar reinicios inesperados y ejecuciones simultáneas del actualizador.
- Validar desinstalación y recuperación tras interrupción en entorno de pruebas.

## 11. Configuración y privacidad

Panel: General, Appearance, Modules, Animations, Displays, Shortcuts, Notifications, Performance, Updates, Extensions, About. Las secciones de funciones futuras pueden ocultarse hasta implementarse.

```json
{
  "schemaVersion": 1,
  "appearance": {"background": "#000000", "opacity": 1.0, "position": "TopCenter", "topMargin": 8, "idleWidth": 130, "idleHeight": 30},
  "animations": {"enabled": true, "reducedMotion": false},
  "behavior": {"startWithWindows": false, "alwaysOnTop": true, "hideOnFullscreen": true, "doNotDisturb": false},
  "modules": {"media": true, "volume": true, "battery": true, "clock": false, "timer": true, "notifications": false, "systemMonitor": false},
  "updates": {"autoCheck": true, "checkIntervalHours": 24, "channel": "stable", "autoInstall": false},
  "privacy": {"telemetry": false}
}
```

Guardar JSON de forma atómica, validar valores y recuperar configuración inválida. No almacenar credenciales de streaming; no registrar títulos multimedia ni contenido de notificaciones por defecto. Las comprobaciones de actualización requieren Internet y pueden revelar IP al servidor; el resto de funciones locales no depende de ellas. No cargar extensiones de terceros sin consentimiento.

## 12. Estructura del repositorio

```text
DynamiCloud/
├── src/
│   ├── DynamiCloud.App/              # Views, ViewModels, Controls, Themes, Animations
│   ├── DynamiCloud.Core/             # Contracts, Models, Events, States
│   ├── DynamiCloud.Application/      # Managers, Services, UseCases
│   ├── DynamiCloud.Infrastructure/   # Windows, Interop, Configuration, Logging, Updates
│   ├── DynamiCloud.Modules/
│   │   ├── Media/                   # Providers, Models, Services, Views
│   │   ├── Battery/
│   │   ├── Volume/
│   │   ├── Clock/
│   │   ├── Timer/
│   │   ├── Updates/
│   │   ├── Notifications/           # Futuro
│   │   ├── SystemMonitor/           # Futuro
│   │   ├── Network/                 # Futuro
│   │   └── Devices/                 # Futuro
│   └── DynamiCloud.SDK/              # Futuro
├── tests/                           # Core, Application, Modules, Integration, Installer
├── browser-extension/               # Futuro DynamiCloud Connect
├── assets/                          # Icons, branding, screenshots
├── docs/                            # Architecture, Design, Modules, Updates, Roadmap
├── installer/                       # Scripts y configuración de empaquetado
├── .github/workflows/               # CI, release, package verification
├── DynamiCloud.sln
├── README.md
├── LICENSE
├── CONTRIBUTING.md
├── CHANGELOG.md
└── SECURITY.md
```

## 13. Requisitos no funcionales y optimización

| Requisito | Meta inicial (no medida) |
|---|---|
| RAM reposo | < 80 MB |
| RAM activo | < 150 MB |
| CPU reposo | < 1% de CPU total |
| Fluidez | 60 FPS base |
| Respuesta a evento | < 100 ms desde recepción hasta inicio de respuesta visual |
| Arranque | < 3 s en equipo de referencia |
| DPI | 100%, 125%, 150%, 200% y cambios entre monitores |
| Resoluciones | 1080p, 1440p, 4K |
| Accesibilidad | Teclado, nombres accesibles, movimiento reducido |
| Privacidad | Sin telemetría por defecto |
| Seguridad | Mínimo privilegio y actualización autenticada |

Medir en equipos de referencia documentados. Evitar polling cuando haya eventos, limitar frecuencia de sensores, suspender módulos desactivados y animaciones invisibles, liberar suscripciones, cachear portadas con límites, evitar bloqueo del hilo UI y agrupar cambios repetitivos. Revisar metas tras prototipo WPF.

## 14. Pruebas y CI/CD

- Unitarias: prioridades, expiración, SemVer, deduplicación, capacidades multimedia y migraciones JSON.
- Integración: GSMTC, Core Audio, batería, cambios DPI, pérdida de conexión y feeds simulados.
- UI: expansión interrumpida, foco, pantalla completa, teclado y negro exacto del fondo.
- Instalación: VM limpia, usuario estándar, instalación, inicio, actualización, archivos bloqueados, fallo de descarga, paquete manipulado, desinstalación y preservación de preferencias.
- Rendimiento: reposo, música, múltiples sesiones y descarga de actualización.
- CI: restaurar, compilar, probar, empaquetar y verificar artefactos en Windows. Release a partir de tag SemVer aprobado, publicar instalador, paquetes de actualización, metadatos autenticados, notas y hashes. Proteger credenciales de firma y no exponerlas en PRs.

## 15. Roadmap

### v0.0.1 — Prototipo visual
- [ ] Ventana flotante WPF, negro absoluto, estados básicos y animaciones.
- [ ] Posicionamiento, foco y DPI.

### v0.0.2 — Núcleo y distribución preliminar
- [ ] MVVM, contratos, EventBus, StateManager, PriorityManager, ModuleManager.
- [ ] Prototipo de instalador y actualizador; verificar estrategia de firma y recuperación.

### v0.1.0 — MVP y primera release instalable
- [ ] Barra flotante y animaciones; modos compacto, expandido y temporal.
- [ ] Multimedia universal GSMTC; pruebas Spotify, YouTube Music, YouTube y medios locales.
- [ ] Selector básico de sesiones, volumen, batería, reloj y temporizadores.
- [ ] Configuración JSON, bandeja, inicio automático opcional.
- [ ] Instalador autocontenido, desinstalador e instancia única.
- [ ] UpdateModule: comprobación, descarga, verificación y aplicación con autorización.
- [ ] CI/CD, pruebas de actualización entre builds y documentación de instalación.
- [ ] Publicar primera release instalable en GitHub Releases.

### v0.2.0 — Personalización y sesiones
- [ ] Panel de configuración ampliado, monitores, atajos, detección de pantalla completa y selección avanzada de sesiones.

### v0.3.0 — Integraciones del sistema
- [ ] Notificaciones, hardware, red, dispositivos, estado dividido y volumen por aplicación.

### v0.4.0 — DynamiCloud Connect
- [ ] Extensión opcional para navegadores, detección de plataformas y permisos explícitos.
- [ ] Integraciones de descargas compatibles y calendario opcional.

### v0.5.0 — Extensibilidad
- [ ] SDK, proveedores personalizados, documentación y administración segura de extensiones.

### v1.0.0 — Primera versión estable
- [ ] Estabilizar módulos, compatibilidad, rendimiento y accesibilidad.
- [ ] Consolidar instalador y actualizador existentes, pruebas de migración y recuperación.
- [ ] Documentación final y release estable.

## 16. Definición de terminado del MVP

La v0.1.0 solo se publica si puede instalarse y desinstalarse en sistemas de prueba compatibles; funciona sin IDE ni runtime externo instalado; detecta sesiones multimedia compatibles; conserva el negro absoluto; no roba foco ante eventos; puede actualizarse de forma autenticada y consentida; mantiene preferencias y sigue funcionando offline. Documentar incompatibilidades y resultados de medición.

## 17. GitHub About

> An open-source, lightweight and modular Dynamic Island-inspired experience for Windows, featuring absolute black aesthetics, universal media controls, native system integration, seamless animations and built-in updates.

**Topics:** `dynamicloud` `dynamic-island` `windows` `wpf` `dotnet` `csharp` `desktop-app` `mvvm` `media-session` `opensource` `widgets` `desktop-customization` `event-driven` `auto-update`

## 18. Referencias técnicas para validación

- Microsoft Learn: https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager
- WPF: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/
- .NET: https://dotnet.microsoft.com/
- Media Session API: https://developer.mozilla.org/en-US/docs/Web/API/Media_Session_API
- Velopack: https://docs.velopack.io/
- GitHub Releases: https://docs.github.com/en/repositories/releasing-projects-on-github

Estas referencias y elecciones son puntos de partida; las APIs, compatibilidad, firma y comportamiento del instalador deben verificarse en el prototipo. No se ha implementado ni probado aún el software.
