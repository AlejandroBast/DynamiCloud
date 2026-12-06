# Instalador y actualizador (prototipo v0.0.2)

Estado: **prototipo**. Valida la estrategia de la especificación (§9 y §10) con
[Velopack](https://docs.velopack.io/) 1.2.161. Todavía no hay releases publicadas.

## Generar paquetes

Requisitos: .NET SDK 10. La herramienta `vpk` se fija en `dotnet-tools.json` y se
restaura sola.

```powershell
./installer/pack.ps1 -Version 0.0.2
```

El script publica la app autocontenida para `win-x64` (sin exigir el runtime de .NET
al usuario) y deja en `artifacts/releases/` (excluido de git):

| Archivo | Uso |
|---|---|
| `DynamiCloud-win-Setup.exe` | Instalador por usuario, sin administrador |
| `DynamiCloud-<v>-full.nupkg` | Paquete completo de actualización |
| `DynamiCloud-<v>-delta.nupkg` | Diferencias con la versión anterior, si existe en la carpeta |
| `releases.win.json`, `RELEASES`, `assets.win.json` | Manifiesto que consulta el actualizador |
| `DynamiCloud-win-Portable.zip` | Generado siempre por Velopack; **no** se publica como descarga principal |

Medido en el prototipo: Setup ≈ 72 MB, paquete completo ≈ 65 MB, delta 0.0.2 → 0.0.3 ≈ 0.1 MB.

## Decisiones

- **Rutas.** Velopack instala en `%LOCALAPPDATA%\DynamiCloud` y borra esa carpeta al
  desinstalar. Los datos del usuario (registros y, más adelante, `settings.json`) viven
  aparte, en `%LOCALAPPDATA%\DynamiCloudData`, para poder conservarlos. La variable
  `DYNAMICLOUD_DATA` cambia esa ruta (útil en pruebas).
- **Arranque.** `Program.Main` ejecuta `VelopackApp.Build().Run()` antes que nada (ganchos
  de instalación, actualización y desinstalación) y después adquiere la instancia única.
- **Origen de actualizaciones.** GitHub Releases de `AlejandroBast/DynamiCloud` por HTTPS.
  Para probar en local, `DYNAMICLOUD_UPDATE_SOURCE=<carpeta con paquetes>`.
- **Consentimiento.** Buscar, descargar e instalar son acciones separadas del menú
  contextual. Instalar pide confirmación porque cierra y reabre la app.
- **Comprobación automática.** `AutoUpdateScheduler`, solo en la versión instalada y con
  `updates.autoCheck` (activado por defecto, desactivable en el menú "Buscar automáticamente").
  Espera 2 min tras arrancar y como mucho una vez cada `checkIntervalHours` (24 h), también
  entre reinicios (`updates.lastCheck` en `settings.json`; un fallo también cuenta). Es
  silenciosa salvo si hay versión nueva. Con `autoInstall` solo se descarga: instalar sigue
  pidiendo confirmación. `channel` aún no se usa (solo versiones estables).
- **Sin degradar.** Si el origen ofrece una versión anterior, se trata como "actualizado".
- **Inicio con Windows.** Opcional y desactivado por defecto. Se registra en
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` apuntando al lanzador estable
  de Velopack (`%LOCALAPPDATA%\DynamiCloud\DynamiCloud.exe`, no a `current\`). El gancho
  `OnBeforeUninstallFastCallback` borra esa entrada al desinstalar.
- **Icono.** `assets/branding/dynamicloud.ico` (16–256 px) se genera desde las formas de
  `icon.svg` con `assets/branding/build-icon.ps1`; lo usan el ejecutable, la bandeja y `vpk --icon`.
- **Aplicación.** Velopack sustituye los binarios con su proceso auxiliar al cerrar la
  app; el módulo nunca sobrescribe archivos en uso.

## Firma y autenticidad — PENDIENTE

Velopack comprueba la suma SHA-256 de cada paquete contra el manifiesto, pero ese
manifiesto procede del mismo origen. **Un hash sin autenticación no basta** (§10). Antes
de la primera release pública (v0.1.0) hay que:

1. Conseguir un certificado de firma de código (o Azure Trusted Signing).
2. Firmar binarios e instalador con `vpk pack --signParams "..."` o `--azureTrustedSignFile`.
3. Verificar la firma Authenticode del paquete descargado antes de aplicarlo, o
   publicar el manifiesto firmado con una clave pública anclada en la app.
4. Mientras no exista firma, indicarlo en las notas de la release y avisar de que
   SmartScreen puede mostrar una advertencia. Nunca pedir que se desactive.

## Recuperación — PENDIENTE DE PROBAR

Velopack conserva la versión actual si la descarga o la verificación fallan (cubierto
por pruebas del `UpdateCoordinator` con un servicio simulado). No se promete rollback
automático tras aplicar una versión defectuosa: la recuperación documentada es
reinstalar con el último `Setup.exe` oficial.

## Prueba de extremo a extremo — 2026-12-06 (equipo de desarrollo, Windows 11)

Versiones de prueba 0.0.90 → 0.0.91 → 0.0.92 → 0.0.93 empaquetadas en un mismo origen local
(`DYNAMICLOUD_UPDATE_SOURCE`), datos en una carpeta temporal (`DYNAMICLOUD_DATA`). El menú
se pulsó con UI Automation. Nota: lanzado desde un proceso empaquetado (MSIX), Windows
virtualizó `%LOCALAPPDATA%` y el registro; el resultado en una sesión normal puede diferir.

| Paso | Resultado |
|---|---|
| Instalación silenciosa (`Setup.exe --silent`), sin administrador | OK en 3 s: `current\`, `Update.exe`, entrada en Aplicaciones (0.0.90), accesos Inicio y **escritorio** |
| Primer arranque | OK. No abre la app tras `--silent` (se lanzó a mano). No toca `%LOCALAPPDATA%\DynamiCloudData` |
| Instancia única | OK: el segundo lanzamiento termina con código 0 |
| Comprobación automática | OK: programada a +2 min en la versión instalada |
| Buscar → Descargar | OK: detecta 0.0.91, descarga el **delta de 179 KB**, reconstruye y verifica; isla "Actualización lista" |
| Instalar y reiniciar → Sí | OK: reabre en 0.0.91 en ~4 s; Aplicaciones muestra 0.0.91 |
| Instalar y reiniciar → No (`IDNO` por mensaje) | OK: misma instancia, sin cambios |
| Reinicio tras responder No | **FALLO**: Velopack aplicó al arrancar la versión descargada y rechazada (0.0.93) |
| Iniciar con Windows (menú) | OK: `HKCU\...\Run` apunta al lanzador estable; settings sincronizado |
| Desinstalación silenciosa con la app abierta | Parcial: gancho OK (borra `Run`), borra accesos y entrada de Aplicaciones, conserva preferencias. **La app sigue abierta** y quedan 98 archivos en uso en `%LOCALAPPDATA%\DynamiCloud` |

Hallazgos y corrección (verificada con 0.0.94 → 0.0.95 el mismo día):

| # | Hallazgo | Corrección | Verificación |
|---|---|---|---|
| 1 | Velopack aplicaba al arrancar una actualización descargada y rechazada | `VelopackApp.SetAutoApplyOnStartup(false)` | Rechazar, salir y reabrir: sigue en 0.0.94 |
| 2 | Desinstalar no cerraba la isla abierta; quedaban archivos en uso | `ExitSignal` (evento con nombre `Local\DynamiCloud.Exit`); el gancho de desinstalación lo activa y espera hasta 5 s | La app se cierra ("Cierre solicitado por el desinstalador") y la carpeta desaparece |
| 3 | Confirmación sin foco, invisible para UI Automation; un clic en "No" terminó instalando (sin explicar) | `MessageBoxW` nativo con `MB_SETFOREGROUND`, `MB_TOPMOST` y "No" por defecto (`MB_DEFBUTTON2`) | En primer plano, visible por UI Automation; Intro = No; "Sí" actualiza |
| 4 | Acceso de escritorio siempre | `vpk pack --shortcuts StartMenuRoot` | Solo acceso en el menú Inicio |
| 5 | 154 MB de working set en reposo | Medición corregida: la meta se compara con memoria privada | 75 MB privados (151 MB working set con bibliotecas compartidas); CPU en reposo ≈ 0 % |

Pendiente de esta lista: paquete alterado (paso 7 de abajo) y desinstalación desde Configuración de Windows.

### Procedimiento manual

En una VM o cuenta de pruebas, no en el equipo de desarrollo principal:

1. `./installer/pack.ps1 -Version 0.0.2` y `-Version 0.0.3` en la misma carpeta.
2. Ejecutar `artifacts/releases/DynamiCloud-win-Setup.exe` (instala 0.0.2 sin administrador).
3. Cerrar la app y abrirla con `DYNAMICLOUD_UPDATE_SOURCE` apuntando a `artifacts\releases`.
4. Clic derecho > Buscar actualizaciones → "Nueva versión disponible 0.0.3".
5. Descargar → Instalar y reiniciar → confirmar. Debe reabrirse en 0.0.3.
6. Comprobar que `%LOCALAPPDATA%\DynamiCloudData\logs` sigue intacto.
7. Alterar un byte de un `.nupkg` y repetir: la descarga debe fallar y conservar la versión.
8. Desinstalar desde Configuración de Windows > Aplicaciones: desaparecen binarios y accesos.

## Integración continua y publicación

- **CI** (`.github/workflows/ci.yml`): en cada push a `main`, `develop`, `feature/**`,
  `release/**` y `hotfix/**`, y en cada pull request a `main`/`develop`. Windows, SDK fijado
  por `global.json`, compilación Release con advertencias como errores y todas las pruebas
  (resultados `.trx` como artefacto).
- **Publicación** (`.github/workflows/release.yml`): al subir una etiqueta `vX.Y.Z`
  (o `vX.Y.Z-beta.N`, que se marca como versión previa). Prueba, descarga la versión anterior
  para generar paquetes delta, ejecuta `installer/pack.ps1` y crea un **borrador** de GitHub
  Release con `vpk upload github`. Los usuarios no reciben nada hasta que el mantenedor revisa
  el borrador y lo publica a mano.

  ```powershell
  git checkout main; git merge --no-ff release/0.1.0; git tag v0.1.0; git push origin main v0.1.0
  ```
