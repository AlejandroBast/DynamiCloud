<div align="center">
  <img src="assets/branding/icon.svg" alt="DynamiCloud — nube blanca con cápsula negra" width="128" height="128" />
  <h1>DynamiCloud</h1>
  <p><strong>One island. Every activity.</strong></p>
  <p>Una experiencia dinámica, minimalista y de código abierto para Windows.</p>
  <p>
    <img src="https://img.shields.io/badge/Status-In%20Development-000000?style=flat-square" alt="En desarrollo" />
    <img src="https://img.shields.io/badge/Version-v0.2.0-000000?style=flat-square" alt="Versión v0.2.0" />
    <img src="https://img.shields.io/badge/Platform-Windows-000000?style=flat-square" alt="Windows" />
    <img src="https://img.shields.io/badge/.NET-10-000000?style=flat-square" alt=".NET 10" />
    <img src="https://img.shields.io/badge/UI-WPF-000000?style=flat-square" alt="WPF" />
  </p>
  <p><a href="#características">Características</a> · <a href="#multimedia-universal">Multimedia</a> · <a href="#instalación">Instalación</a> · <a href="#arquitectura">Arquitectura</a> · <a href="#roadmap">Roadmap</a> · <a href="#contribuciones">Contribuciones</a></p>
</div>

---

## ¿Qué es DynamiCloud?

**DynamiCloud** es un proyecto de aplicación de escritorio de código abierto, inspirado en el concepto de Dynamic Island, que busca transformar la manera en que interactuamos con las actividades de Windows.

Una pequeña isla flotante, ubicada inicialmente en la parte superior de la pantalla, se adapta al contenido que necesita mostrar: música, videos, temporizadores, volumen, batería, notificaciones y otros eventos del sistema. Al interactuar con ella, se expande para ofrecer controles sin interrumpir el flujo de trabajo.

El proyecto no busca replicar una interfaz móvil de forma literal, sino desarrollar una experiencia propia para el escritorio: rápida, modular, personalizable y privada.

> **Estado del proyecto:** v0.2.0, con panel de configuración, varios monitores, atajos globales, ocultación en pantalla completa y selección de sesiones multimedia. Las funciones marcadas para versiones posteriores siguen siendo objetivos propuestos. Novedades y limitaciones en [docs/releases/0.2.0.md](docs/releases/0.2.0.md) (versión anterior: [0.1.0](docs/releases/0.1.0.md)).

## Características

| Módulo | Funcionalidad prevista | Versión objetivo |
| --- | --- | --- |
| Dynamic Island | Barra flotante negra, estados adaptativos y animaciones | v0.1.0 |
| Universal Media | Control de sesiones multimedia de cualquier origen compatible | v0.1.0 |
| Volume | Volumen general, silencio y dispositivo de salida | v0.1.0 |
| Battery | Estado energético, carga y batería baja | v0.1.0 |
| Clock & Timer | Reloj, cronómetro y temporizadores | v0.1.0 |
| Updates | Comprobación, descarga, verificación e instalación de actualizaciones | v0.1.0 |
| Settings | Preferencias locales, bandeja e inicio automático opcional | v0.1.0 |
| Settings Panel | Ventana de configuración con cambios al momento | v0.2.0 |
| Displays & Shortcuts | Múltiples monitores, atajos y pantalla completa | v0.2.0 |
| Notifications | Notificaciones compatibles de Windows | v0.3.0 |
| System Monitor | CPU, GPU, RAM, VRAM, disco, red y sensores disponibles | v0.3.0 |
| Devices | Eventos de dispositivos USB y Bluetooth compatibles | v0.3.0 |
| DynamiCloud Connect | Extensión opcional para navegadores | v0.4.0 |
| Downloads & Calendar | Integraciones compatibles de descargas y calendario | v0.4.0 |
| Extensions | SDK y proveedores multimedia personalizados | v0.5.0 |

### Principios del proyecto

- **Absolute Black:** fondo negro puro `#000000`, siempre opaco.
- **Performance First:** minimizar recursos y priorizar eventos nativos.
- **Universal Media:** trabajar con sesiones, no con marcas de streaming.
- **Native Integration:** utilizar las interfaces disponibles de Windows.
- **Privacy First:** procesamiento local y sin telemetría por defecto.
- **Open Source:** arquitectura preparada para contribuciones y extensiones.

## Diseño e identidad visual

El icono oficial elegido combina una nube blanca y una cápsula negra sobre una base de negro absoluto. La nube representa ligereza y flotación; la cápsula, la interfaz dinámica. El logotipo es vectorial y monocromático.

| Color | HEX | Uso |
| --- | --- | --- |
| Absolute Black | `#000000` | Fondo principal e identidad |
| Pure White | `#FFFFFF` | Texto e iconografía |
| Deep Black | `#0A0A0A` | Superficies secundarias |
| Carbon Black | `#171717` | Controles y hover |
| Neutral Gray | `#8A8A8A` | Información secundaria |
| Green | `#30D158` | Estados positivos |
| Blue | `#0A84FF` | Información y actualizaciones |
| Red | `#FF453A` | Alertas |
| Orange | `#FF9F0A` | Temporizadores |

El fondo de la isla no tendrá degradados, sombras ni transparencia interna por defecto. La transparencia se limita al exterior de su silueta. Se propone Segoe UI Variable, con Segoe UI como alternativa, y controles accesibles mediante teclado.

### Estados visuales

| Estado | Comportamiento |
| --- | --- |
| Idle | Cápsula mínima de 130 × 30 DIP |
| Active | Resumen de una actividad persistente |
| Expanded | Información detallada y controles |
| Temporary | Evento breve, con retorno al estado anterior |
| Split | Dos actividades simultáneas (versión posterior) |
| Alert | Evento de alta prioridad |
| Hidden | Ocultación según preferencias y pantalla completa |

Las animaciones interpolarán dimensiones, posición y radios de borde desde el estado actual; no deberán robar el foco al presentar eventos. El movimiento reducido será una opción de accesibilidad. No se muestran capturas de la aplicación porque todavía no se dispone de una interfaz implementada y verificada.

## Multimedia universal

DynamiCloud no dependerá de las APIs particulares de Spotify, YouTube ni de ningún servicio de streaming. Su motor multimedia trabajará con un modelo común de sesión y sus capacidades disponibles.

### Compatibilidad objetivo

| Tipo | Plataformas candidatas para pruebas |
| --- | --- |
| Música | Spotify, YouTube Music, Apple Music, Amazon Music, Deezer, Tidal, SoundCloud |
| Video | YouTube, Netflix, Disney+, Crunchyroll |
| Directos | Twitch, YouTube Live y otros reproductores web |
| Local y servidores multimedia | VLC, Windows Media Player, Plex, Jellyfin |
| Otros | Podcasts, radio en línea y aplicaciones futuras compatibles |

La compatibilidad real depende de los metadatos, sesiones y controles que exponga cada aplicación o navegador. Spotify, YouTube Music y YouTube serán casos de prueba prioritarios de la v0.1.0; no constituyen una lista cerrada de servicios.

### Estrategia de integración

- **WindowsMediaProvider (v0.1.0):** usa GSMTC (`GlobalSystemMediaTransportControlsSessionManager`) para detectar y controlar sesiones nativas sin solicitar cuentas adicionales de streaming.
- **BrowserMediaProvider (v0.4.0):** extensión opcional DynamiCloud Connect, con Media Session API, `HTMLMediaElement` y Native Messaging. Solicitará permisos limitados; no intentará eludir DRM.
- **CustomMediaProvider (v0.5.0):** contrato extensible para integraciones adicionales.

```mermaid
flowchart TD
    A[Aplicaciones nativas] --> W[Windows GSMTC]
    B[Servicios web] --> W
    B --> E[DynamiCloud Connect - futuro]
    W --> U[Universal Media Engine]
    E --> U
    U --> S[Media Session Manager]
    S --> P[Priority Manager]
    P --> V[DynamiCloud UI]
```

La UI mostrará título, artista o canal, portada, duración, progreso y controles únicamente cuando estén disponibles. Habrá selección de sesiones y un modo automático que siga la sesión actual de Windows. Se evitará duplicar sesiones procedentes de distintos proveedores. El indicador de transmisión en directo solo aparecerá cuando exista información suficiente.

## Instalación

### Usuarios finales

La **v0.1.0 es la primera versión instalable** de DynamiCloud. El instalador incluye todo lo necesario (no hace falta instalar .NET) y no pide permisos de administrador.

1. Descargar `DynamiCloud-win-Setup.exe` desde [GitHub Releases](https://github.com/AlejandroBast/DynamiCloud/releases).
2. Ejecutarlo. El instalador aún **no está firmado**: si SmartScreen avisa, comprobar que el archivo procede de la página oficial de Releases.
3. Abrir DynamiCloud desde el menú Inicio. La isla aparece arriba al centro; clic derecho en ella o en el icono de la bandeja para ver el menú, y "Configuración…" para el panel de preferencias.
4. Las actualizaciones se buscan solas como mucho una vez al día y solo se instalan tras confirmarlo.

Para desinstalar: Configuración de Windows > Aplicaciones > DynamiCloud. Las preferencias se conservan en `%LOCALAPPDATA%\DynamiCloudData`.

### Requisitos previstos

- Windows 10 o Windows 11 en versiones compatibles con .NET 10 y con las APIs utilizadas; la matriz de soporte se validará antes de publicar.
- Arquitectura x64 inicialmente; ARM64 se evaluará posteriormente.
- Instalación autocontenida de .NET, sin instalar el SDK para utilizar la aplicación.
- Conexión a Internet solo cuando la función lo requiera, por ejemplo, para buscar actualizaciones o usar servicios de streaming.

La instalación por usuario, desinstalador registrado, instancia única, inicio automático opcional y persistencia de preferencias serán requisitos del MVP. No se recomienda desactivar SmartScreen ni antivirus.

### Desarrollo local

Requisitos: Windows, .NET 10 SDK, Git y un IDE compatible con WPF. Desde la raíz:

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release
dotnet run --project src/DynamiCloud.App
```

Para generar el instalador: `./installer/pack.ps1 -Version 0.2.0` (detalles en [docs/INSTALLER.md](docs/INSTALLER.md)). La compilación de desarrollo no sustituye las pruebas del instalador oficial.

## Actualizaciones integradas

`UpdateModule` estará disponible desde **v0.1.0**. Consultará releases oficiales, identificará versiones nuevas mediante SemVer, mostrará las notas de cambios, descargará paquetes verificables y delegará su aplicación al mecanismo de instalación.

```mermaid
flowchart LR
    A[Comprobar] --> B[Informar]
    B --> C[Descargar con permiso]
    C --> D[Verificar autenticidad e integridad]
    D --> E[Instalar con confirmacion]
    E --> F[Reabrir y validar]
```

- Comprobación periódica configurable y búsqueda manual.
- Origen oficial HTTPS y validación criptográfica de autenticidad e integridad.
- Descarga con progreso, cancelación y opción de posponer.
- Confirmación antes de cerrar o reiniciar la aplicación.
- Conservación de preferencias y migración de configuración.
- Manejo de errores de red y recuperación documentada; ninguna actualización debe impedir utilizar funciones offline.

**Velopack** es el candidato propuesto para unificar instalación y actualización. Su idoneidad, firma y recuperación se validarán en el prototipo. No se garantiza rollback automático hasta comprobar su implementación.

## Arquitectura

DynamiCloud utilizará MVVM, separación por capas y un núcleo modular orientado a eventos. Los módulos se comunicarán mediante contratos; el núcleo no dependerá de WPF ni de servicios específicos de streaming.

```mermaid
flowchart TD
    UI[WPF Views] --> VM[ViewModels]
    VM --> APP[Application Layer]
    APP --> CORE[Core - Contracts and State]
    MOD[Feature Modules] --> CORE
    INF[Infrastructure] --> CORE
    MOD --> INF
    INF --> OS[Windows APIs]
    INF --> REL[Official Release Feed]
```

| Componente | Responsabilidad |
| --- | --- |
| EventBus | Distribución de eventos tipados |
| StateManager | Estado visual actual |
| PriorityManager | Resolución de actividades simultáneas |
| ActivityManager | Actividades persistentes y temporales |
| ModuleManager | Ciclo de vida de módulos |
| AnimationEngine | Transiciones fluidas e interrumpibles |
| LayoutManager | Tamaño, posición y anclaje |
| SettingsManager | Preferencias persistentes |
| DisplayManager | Monitores y escalado DPI |
| UpdateManager | Orquestación de actualizaciones |
| Universal Media Engine | Normalización y control multimedia |

Los eventos temporales se agruparán cuando sean repetitivos. Las alertas críticas tendrán prioridad sobre actividades como música, y la barra restaurará la actividad anterior que siga vigente al terminar el evento.

## Stack tecnológico

| Área | Tecnología propuesta |
| --- | --- |
| Lenguaje | C# |
| Runtime | .NET 10 LTS |
| Interfaz | WPF / XAML |
| Presentación | MVVM / CommunityToolkit.Mvvm |
| Integración Windows | Win32 / WinRT / P/Invoke |
| Inyección de dependencias | Microsoft.Extensions.DependencyInjection |
| Configuración | System.Text.Json |
| Logging | Serilog |
| Hardware | LibreHardwareMonitor (opcional) |
| Pruebas | xUnit |
| Instalación / actualización | Velopack (candidato) |
| CI/CD | GitHub Actions / GitHub Releases |

### Estructura propuesta del repositorio

```text
DynamiCloud/
├── src/
│   ├── DynamiCloud.App/
│   ├── DynamiCloud.Core/
│   ├── DynamiCloud.Application/
│   ├── DynamiCloud.Infrastructure/
│   ├── DynamiCloud.Modules/
│   │   ├── Media/
│   │   ├── Volume/
│   │   ├── Battery/
│   │   ├── Clock/
│   │   ├── Timer/
│   │   └── Updates/
│   └── DynamiCloud.SDK/       # Futuro
├── tests/
├── assets/
│   └── branding/
│       └── icon.svg
├── docs/
│   └── SPECIFICATION.md
├── installer/
├── .github/
│   └── workflows/
├── DynamiCloud.sln
├── README.md
├── LICENSE
└── CONTRIBUTING.md
```

El árbol representa la estructura objetivo; no afirma que los proyectos, workflows ni archivos legales ya estén creados.

## Rendimiento, seguridad y privacidad

| Indicador | Objetivo inicial |
| --- | --- |
| RAM en reposo | Menos de 80 MB |
| RAM en actividad | Menos de 150 MB |
| CPU en reposo | Menos del 1 % |
| Animaciones | 60 FPS como base, hasta 120 FPS si se valida |
| Respuesta a eventos | Menos de 100 ms desde recepción |
| Inicio | Menos de 3 s |

Estos números son **metas de diseño, no benchmarks medidos**. Se definirán escenarios de prueba reproducibles para verificarlos.

DynamiCloud priorizará suscripciones a eventos, cancelación de tareas, cachés limitadas y suspensión de animaciones invisibles. Las preferencias se guardarán localmente en JSON, en una ruta de datos bajo `%LOCALAPPDATA%\DynamiCloud\` separada de los binarios administrados por el instalador. No se requiere servidor propio ni cuenta de usuario adicional para el núcleo. No se recopilará telemetría por defecto; las integraciones opcionales solicitarán permisos explícitos cuando corresponda.

## Roadmap

| Versión | Alcance |
| --- | --- |
| v0.0.1 | Prototipo de interfaz, negro absoluto, estados, DPI y animaciones |
| v0.0.2 | Núcleo modular y prototipo de instalador y actualizador |
| v0.1.0 | MVP, primera release instalable, multimedia universal y actualizaciones integradas |
| **v0.2.0** | **Personalización avanzada, monitores, pantalla completa, atajos y sesiones** |
| v0.3.0 | Notificaciones, hardware, red, dispositivos, estado dividido y volumen por aplicación |
| v0.4.0 | DynamiCloud Connect, descargas y calendario opcional |
| v0.5.0 | SDK y proveedores externos |
| v1.0.0 | Primera versión estable, optimización, accesibilidad y compatibilidad validada |

### Checklist de la v0.1.0

- [ ] Barra flotante de negro absoluto y animaciones adaptativas.
- [ ] Motor GSMTC y selector básico de sesiones.
- [ ] Pruebas con Spotify, YouTube Music, YouTube y archivos locales.
- [ ] Módulos de volumen, batería, reloj y temporizador.
- [ ] Motor de prioridades y recuperación de actividades.
- [ ] Preferencias JSON, bandeja e inicio automático opcional.
- [ ] Instalador autocontenido y desinstalador funcionales.
- [ ] UpdateModule con paquetes autenticados y autorización del usuario.
- [ ] Pruebas de actualización entre compilaciones y conservación de datos.
- [ ] CI/CD, documentación y publicación de la primera release instalable.

## Contribuciones

Las contribuciones estarán orientadas a mejorar la experiencia, compatibilidad, accesibilidad, documentación y rendimiento. Cuando el repositorio esté habilitado para desarrollo, se propone el siguiente flujo:

1. Abrir un issue con el problema o propuesta.
2. Crear un fork y una rama descriptiva.
3. Implementar cambios pequeños, desacoplados y con pruebas cuando corresponda.
4. Enviar un pull request explicando el alcance y las verificaciones realizadas.

Los módulos nuevos deben respetar los contratos del núcleo, detener sus tareas al desactivarse y no requerir permisos innecesarios. Los problemas de seguridad deberán comunicarse mediante un canal privado del mantenedor, una vez configurado.

## Documentación

- [Especificación técnica completa](docs/SPECIFICATION.md)
- [Icono SVG oficial elegido](assets/branding/icon.svg)
- [Microsoft Learn: GSMTC](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager)
- [Microsoft Learn: WPF](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/)
- [MDN: Media Session API](https://developer.mozilla.org/en-US/docs/Web/API/Media_Session_API)
- [Velopack](https://docs.velopack.io/)

## Licencia

Licencia propuesta: **MIT**. Deberá incorporarse el archivo `LICENSE` con los titulares de derechos correspondientes antes de publicar el proyecto como código abierto. Las dependencias de terceros conservarán sus propias licencias.

DynamiCloud es un proyecto independiente, inspirado en un concepto de interfaz; no está afiliado a Apple, Microsoft ni a los servicios multimedia mencionados.

---

<div align="center">
  <img src="assets/branding/icon.svg" width="40" height="40" alt="DynamiCloud" />
  <p><strong>DynamiCloud</strong><br/>Less distraction. More control.</p>
</div>
