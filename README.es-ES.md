# Console Mode — fork para Samsung Tizen

Este fork de [Console Mode, creado por lippdev](https://github.com/lippdev/consolemode), añade búsqueda de TV Samsung Tizen, encendido con confirmación y selección automática del HDMI del PC. El proyecto original conserva su autoría y licencia.

Convierte tu PC con Windows en una **consola** con un clic: enfoca la TV, apaga las demás pantallas, cambia el audio y abre la interfaz de tus juegos. Al salir del juego, tu escritorio vuelve solo.

[English](README.md) · [Português (Brasil)](README.pt-BR.md) · Español · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Русский](README.ru-RU.md) · [Polski](README.pl-PL.md)

![Windows](https://img.shields.io/badge/Windows-10%2F11-blue)
[![Samsung Tizen](https://img.shields.io/badge/Samsung-Tizen-1428A0)](docs/GUIDE.es-ES.md#samsung-tizen-red)
![Licencia](https://img.shields.io/github/license/SENTII1337/consolemode)

https://github.com/user-attachments/assets/9f244c06-76e5-4ccb-ab66-e637eae900ec

> Abre los juegos con tu lanzador habitual. Encontrarás los perfiles y el historial de partidas en **Sistema → Al entrar en modo consola**.

## Inicio y atajos del mando

En **Inicio**, pulsa **A / ✕** en un lanzador (o haz clic) para iniciar la sesión con las comprobaciones de pantalla habituales. Las pantallas y los ajustes de la sesión están en la pestaña **Sesión**. La prueba de conexión del televisor en **Sistema → TV** solo se ejecuta cuando la solicitas. Los atajos del mando están en **Sistema → Mando**.

## Descarga

Descarga este fork con integración Samsung Tizen:

- **[Instalador EXE x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Setup-x64.exe)** — guarda la configuración en `%LOCALAPPDATA%\ConsoleMode`.
- **[EXE portable x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.exe)** — extrae sus componentes localmente en el primer inicio y guarda la configuración en `ConsoleMode_Data` junto al EXE.
- **[ZIP portátil x64](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/ConsoleMode-Portable-x64.zip)** — Extrae todo el archivo y ejecuta `ConsoleMode.exe`. Este paquete se actualiza manualmente.
- [Sumas de comprobación SHA-256](https://github.com/SENTII1337/consolemode/releases/download/v1.7.5/SHA256SUMS.txt)

Los tres paquetes incluyen los runtimes de .NET y Windows App SDK. El actualizador consulta las [releases de este fork](https://github.com/SENTII1337/consolemode/releases). También están disponibles el [código fuente](https://github.com/SENTII1337/consolemode/tree/main) y la [guía de compilación en Windows](docs/GUIDE.md#build-from-source-windows) (en inglés).

Las [releases originales de lippdev](https://github.com/lippdev/consolemode/releases/latest) y `winget install lippdev.ConsoleMode` instalan el proyecto original y no incluyen estos cambios del fork.

Windows 10 u 11, más [Steam](https://store.steampowered.com/) (Big Picture), [Playnite](https://playnite.link/) o la aplicación Xbox. [RTSS](https://www.guru3d.com/files-details/rtss-rivatuner-statistics-server-download.html) es opcional, para el límite de FPS y el contador de FPS.

En **Sistema → Extras opcionales**, detecta RTSS o confirma su instalación con WinGet.

## Configuración inicial e idioma polaco

La primera apertura interactiva muestra un asistente de tres pasos: TV, pantalla y modo de vídeo, e iniciador con prueba de la TV. El escritorio de Windows solo cambia al iniciar una sesión. Puedes repetirlo desde **Sistema → Aplicación → Configuración inicial**.

La aplicación y el instalador incluyen **Polski**. Se selecciona automáticamente con Windows en polaco o al elegirlo en el instalador, y también desde **Sistema → Aplicación → Idioma**. Ahora hay siete idiomas disponibles.

## Jugar con mando

- Cambia entre **Inicio**, **Sesión** y **Sistema** con **LB / RB** o **L1 / R1**. Inicia el juego desde el lanzador elegido. En **Sistema**, pulsa **X / □** o **Ctrl+F** para buscar ajustes.
- Edita o elimina los perfiles guardados en **Sistema → Al entrar en modo consola → Perfiles por juego**. Para activar o consultar el historial local, abre **Sistema → Al entrar en modo consola → Historial de juego**.
- **LB / RB**, **L1 / R1** o **F2** recorren las tres pestañas del menú de la sesión: **Rápido** (volumen, pantalla, sonido, FPS, perfil del juego), **Ventanas** y **Herramientas**. En el volumen, **◀ ▶** lo cambian y **A / ✕** lo silencia. **Volver al PC** está siempre abajo.
- Los ajustes rápidos comprueban si hay modos de pantalla y salidas de audio disponibles. Abre cada opción para ver la lista actual. Si desconectas la TV o los auriculares, revisa el dispositivo seleccionado antes de confirmar.
- Las indicaciones de los botones se adaptan al cambiar entre Xbox y PlayStation. La descripción de la batería sigue el idioma que elijas.
- Pulsa **Guardar** para confirmar un límite de FPS personalizado. **Sin límite** en el perfil del juego suspende el límite de RTSS hasta que cierres el juego.
- Cancela la preparación con **B / ○** o **Esc**. Para recuperar el escritorio, pulsa **Ctrl+Alt+Mayús+R** si está disponible o elige **Restaurar pantallas** en la bandeja.

La [guía de uso y recuperación](docs/GUIDE.es-ES.md) explica el historial local, el cambio de plan de energía y el reposo experimental de Samsung. Las tres opciones están desactivadas de forma predeterminada.

## Samsung Tizen

> Samsung y Android TV guardan direcciones de Wake-on-LAN distintas. Si ya usas Android TV, deja sin marcar el control de Samsung en el asistente para conservar tu configuración.

1. Para la primera configuración, enciende la TV y conecta el PC y la TV a la misma red local. En la TV activa **Encender con dispositivo móvil (Power On with Mobile)** e **IP Remote**, en Ajustes → Todos los ajustes → Conexión → Red → Configuración para expertos (los nombres pueden variar).
2. Elige la Samsung conectada como **pantalla de juego** y selecciona **Samsung Tizen (red)** en **Sistema → TV**.
3. Pulsa **Buscar televisores Samsung**: se rellenan el IP y el MAC de la conexión activa. Si aparecen varias TV, elige la tuya; también puedes introducir las direcciones manualmente.
4. Pulsa **Probar TV** y acepta la autorización en la TV. La vinculación queda guardada y cifrada para este usuario de Windows en este PC, por lo que normalmente basta con autorizar una vez.

Al iniciar otra sesión, la aplicación envía Wake-on-LAN, solicita el encendido por IP Remote, espera su confirmación y selecciona el HDMI detectado. **La imagen y el audio van por el cable HDMI; la red local solo controla la TV.** El puerto se obtiene de los datos EDID en conexiones directas a HDMI 1–4; receptores, adaptadores o datos ausentes pueden impedir la detección.

La compatibilidad depende de las funciones locales que ofrezcan el modelo y su firmware. El protocolo se ha comprobado con una **Samsung Q77D**; no se garantiza que todos los modelos Tizen permitan buscar, encender y seleccionar HDMI. Si falla la preparación, se conservan los monitores del escritorio o se restauran si ya se habían cambiado. En **Sistema → TV** puedes ajustar los intentos, el tiempo de confirmación y la entrada HDMI de cada TV. El reposo experimental exige que esta sesión haya encendido esa TV, confirmado la entrada y restaurado el escritorio en otra pantalla. [Configuración y límites](docs/GUIDE.es-ES.md#control-de-la-tv).

## Cómo funciona

1. Elige la pantalla de juego y qué hacer con las demás. Windows aplica los cambios al iniciar la sesión.
2. Selecciona un lanzador en **Inicio**, o usa el acceso directo de un clic del escritorio. La primera vez en una pantalla nueva, la TV pregunta "¿Ves esta pantalla?" y, si nadie responde, todo vuelve atrás solo.
3. Usa **Volver al PC** para restaurar pantallas, audio y resolución. Cerrar Big Picture o Playnite iniciado directamente también restaura; en sesiones del Menú de Console Mode, vuelve al menú en la TV.

¿Prefieres el sofá? Con la aplicación en la bandeja, mantén pulsado tu atajo del mando y empieza desde ahí.

En perfiles nuevos el atajo del panel solo funciona durante la sesión. Tras actualizar, si el menú no tiene atajo, se ofrece la combinación una vez. Se conservan las asignaciones existentes. Cambia o elimina atajos en **Sistema → Mando**. La aplicación avisa de conflictos. **Select + X / Create + □** abre por defecto la Vista de tareas.

**Gestos del botón PS / Guide.** Una pulsación abre Steam Big Picture en el escritorio o mantiene la superposición de Steam en el juego. Dos pulsaciones muestran Console Mode. Mantén 5 segundos para su superposición. Las combinaciones conservan sus acciones. Para asignar otra acción al botón de inicio, desactiva primero **Gestos del botón PS / Guide** en **Sistema → Mando**.

Tras actualizar, desactiva **Menú de la sesión fuera del modo consola** para usar el atajo solo en la sesión. Si has asignado PS o Xbox Guide a Home, selecciona **Acción del botón Home → Iniciar sesión de consola** para iniciar la sesión desde el escritorio y dejar el botón libre para Steam durante la partida.

| Atajo del mando | Qué hace | Sugerido |
|---|---|---|
| Mantén tu atajo para **abrir** | Entra en el modo consola desde la bandeja | **Home** (Xbox / PS) con los gestos desactivados |
| Mantén tu atajo del **menú** | Panel rápido, volumen y vuelta al juego | **Select + Y** (Create + △) |
| Mantén tu atajo para **volver al PC** | Volver al PC | **Start + Select** (Options + Create) |

Si DHCP cambia la dirección de la TV, la aplicación puede buscar y recuperar la misma TV por su identidad guardada o MAC activo. Conserva la vinculación al cambiar el IP y no sustituye silenciosamente la TV por otra. Hay que comprobar esta recuperación en cada red y modelo.

## Abrir primero el menú y después jugar en la TV

1. Si quieres abrir Inicio a pantalla completa, asigna un atajo independiente en **Sistema → Mando** y elige **Abrir menú de Console Mode** como acción del botón Home.
2. Por defecto, PS / Xbox Guide queda libre para Steam durante la partida. Si lo asignas, **Guide button focuses Steam** también puede abrir Steam. Cambia la combinación si responden ambos.
3. En Inicio, selecciona **Menú de Console Mode**. La aplicación prepara la TV y mueve su propio menú a pantalla completa en ella, sin abrir todavía un iniciador externo.
4. Elige Steam Big Picture, Playnite, Xbox o una aplicación y pulsa **Abrir iniciador seleccionado**. Cerrar Big Picture, Playnite o la aplicación observada vuelve al menú de Console Mode en la TV y mantiene la sesión activa.

**Volver al PC** restaura el escritorio y devuelve la ventana de Console Mode a su estado anterior. Elegir directamente Steam, Playnite u otro iniciador mantiene el inicio directo original; abrir primero el menú es opcional.

Con la acción Home configurada para mostrar el menú y su atajo definido, cerrar la ventana principal con **X** mantiene Console Mode en la bandeja para que PS / Xbox pueda abrirla de nuevo. **Salir** en el menú de la bandeja cierra la aplicación por completo.

## Notificaciones de Windows y ajustes opcionales del instalador

**Silenciar notificaciones al jugar** está activado por defecto en los ajustes de Sistema. En versiones compatibles de Windows, el modo silencioso empieza después de preparar la pantalla de juego y confirmar su imagen. Al volver al PC se restaura el estado anterior; la recuperación también trata sesiones interrumpidas. Se conserva un perfil de notificaciones diferente elegido manualmente durante la sesión. Las alarmas de Windows pueden seguir apareciendo.

El instalador ofrece dos opciones separadas y desmarcadas: ocultar preguntas de acceso del firewall en redes privadas/públicas y desactivar UAC en todo Windows. Solo las opciones elegidas expresamente solicitan una autorización de administrador conjunta. No se recuerdan al reinstalar y las actualizaciones silenciosas siempre las omiten. Ocultar preguntas mantiene el firewall y sus reglas, sin conceder acceso a la red. Desactivar UAC reduce la protección y requiere reinicio manual. El instalador nunca fuerza un reinicio; desinstalar Console Mode conserva estos ajustes de Windows.

## Volver al juego

Mantén **Create + △** o **View/Select + Y** durante **1 segundo** para abrir el panel compacto. Suelta y repite para cerrarlo. **○ / B / Esc** retrocede un nivel y, en la raíz, devuelve el foco a la ventana anterior del juego si sigue abierta. La sesión continúa.

El juego o Steam también pueden recibir los botones. Si se detecta la superposición de Steam en primer plano, el panel no se abre. No se garantiza el control exclusivo, la pausa ni la visibilidad en pantalla completa exclusiva. Prueba el modo sin bordes u otro atajo.

## Volver al PC

Pulsa **Volver al PC (Back to the PC)** en Console Mode o elige **Restaurar configuración (Restore setup)** en el menú de su icono junto al reloj de Windows. Salir de una sesión iniciada directamente en Steam Big Picture o Playnite también restaura las pantallas, el audio y la resolución.

El atajo del mando para volver al PC solo funciona si lo configuras en **Sistema → Mando**. Por ejemplo, puedes asignar **Start + Select** y mantenerlo pulsado durante un segundo; no está activado de forma predeterminada.

## Funciones

- Oculta las demás pantallas **desconectándolas**, con **pantallas negras** o por **DDC/CI**, todo con las propias API de Windows: no se incluye ninguna herramienta de terceros de pantalla o audio
- **Resolución y frecuencia de actualización** por pantalla, **HDR**, **VRR** y **límite de FPS** (RTSS) mientras juegas
- **Contador de FPS** sobre el juego (RTSS) en una tarjeta de tres tamaños: solo FPS, compacto (uso de CPU, GPU y RAM), detallado (relojes, temperatura y memoria de la GPU) o tu propia disposición
- **Sistema → Extras opcionales → Modo de bajo consumo de recursos** libera las imágenes de Inicio en segundo plano y actualiza los datos del equipo cada 3 s. Los FPS, el tiempo de fotograma y los atajos del mando mantienen su ritmo habitual.
- **Perfiles por juego** para Steam y procesos de juego indicados manualmente, incluso si se inician desde Epic Games Launcher. Guarda la resolución, el HDR, el límite de FPS y el audio en el menú de la sesión.
- El audio va a la TV (o a cualquier salida) y vuelve después
- [Control de la TV por la red](docs/GUIDE.es-ES.md#control-de-la-tv): Samsung Tizen con búsqueda de TV, confirmación de encendido y selección automática de HDMI; Google TV / Android TV con comandos opcionales y reposo al volver al PC
- Abre **Steam Big Picture**, **Playnite a pantalla completa** o el **modo Xbox**, y envía Steam a la bandeja al volver al PC
- **Menú de la sesión** sobre el juego: cambia o cierra las ventanas abiertas, ajusta volumen, resolución, audio, FPS y HDR, oculta el puntero del ratón o muévelo con el mando, y explora tus archivos con [ControlFS](https://github.com/nextestudios/ControlFS) y la web con [JoyChromium](https://github.com/lippdev/joychromium)
- Una interfaz al estilo de las consolas, hecha para la TV, que también funciona con ratón y teclado (pantalla completa, mandos de Xbox y PlayStation, pestañas con LB/RB, un fondo de pantalla propio o tus portadas de Steam de fondo), con un recorrido guiado la primera vez que la abres
- Automatización con los enlaces `consolemode://start` / `stop` / `menu` (Stream Deck, scripts) y una [API de control local](docs/GUIDE.es-ES.md#api-de-control-local)
- Inglés, portugués, español, alemán, francés, ruso y polaco

Las novedades de cada versión están en el [CHANGELOG.en-US.md](CHANGELOG.en-US.md) (en inglés).

## Más

- [Guía](docs/GUIDE.es-ES.md): modos y restauración, API de control, HDR/VRR/FPS, solución de problemas
- **Comentarios:** el botón junto a Ajustes en la aplicación, o [este formulario](https://github.com/lippdev/consolemode/issues/new?template=feedback.yml). Una ⭐ ayuda a que otros jugadores de sofá encuentren el proyecto.
- Las versiones todavía no están firmadas digitalmente, así que Windows SmartScreen o un antivirus pueden avisar al descargarlas; todo el código fuente está aquí.
- ¿Quieres ayudar a traducir? Consulta [docs/TRANSLATING.md](docs/TRANSLATING.md).

[GNU Affero General Public License v3.0 only](LICENSE) · [Avisos de terceros](THIRD_PARTY_NOTICES.md) · [Política de firma de código](docs/CODE_SIGNING.md)

*Esta página es una traducción del README en inglés. Si algo no coincide, la versión en inglés es la vigente.*

## Inicio y tareas en segundo plano

Si Console Mode se inicia en la bandeja del sistema, carga la pantalla de inicio la primera vez que abres la ventana principal. Puedes usar el menú de sesión sin cargar la pantalla de inicio.

La lectura del mando reutiliza sus búferes. La actualización de pantallas comparte la enumeración de modos y solo escribe la caché opcional cuando cambia. El fondo se carga al mostrar la ventana principal; la capacidad de despertar con el mando se consulta al abrir Sistema → Mando y después de activarla. Se mantienen los intervalos de lectura y la recuperación de pantallas. La selección del mando usa búferes preparados sin asignaciones por consulta. Las búsquedas repetidas reutilizan los datos Steam sin cambios y siguen comprobando ejecutables no disponibles.

## Mandos e inicio de sesión en Windows

En una sesión de Steam Big Picture, Console Mode puede activar el ratón con mando para los accesos directos de GOG compatibles y el REDlauncher de las ediciones de Steam de Cyberpunk 2077 y The Witcher 3. Quedan pendientes las pruebas de los gestos PS / Guide con mandos físicos y del foco del lanzador.

El componente opcional de inicio de sesión en Windows se ofrece por separado. La contraseña y el PIN se probaron en una máquina virtual. Falta comprobar la conexión de mandos físicos antes de iniciar sesión. Consulta la [guía](docs/GUIDE.es-ES.md) y las [notas del componente](tools/ConsoleMode.ControllerAccess/README.md).
