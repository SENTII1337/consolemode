# Console Mode — fork para Samsung Tizen

Este fork de [Console Mode, creado por lippdev](https://github.com/lippdev/consolemode), añade búsqueda de TV Samsung Tizen, encendido con confirmación y selección automática del HDMI del PC. El proyecto original conserva su autoría y licencia.

Convierte tu PC con Windows en una **consola** con un clic: enfoca la TV, apaga las demás pantallas, cambia el audio y abre la interfaz de tus juegos. Al salir del juego, tu escritorio vuelve solo.

[English](README.md) · [Português (Brasil)](README.pt-BR.md) · Español · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Русский](README.ru-RU.md)

![Windows](https://img.shields.io/badge/Windows-10%2F11-blue)
[![Samsung Tizen](https://img.shields.io/badge/Samsung-Tizen-1428A0)](docs/GUIDE.es-ES.md#samsung-tizen-red)
![Licencia](https://img.shields.io/github/license/lippdev/consolemode)

https://github.com/user-attachments/assets/9f244c06-76e5-4ccb-ab66-e637eae900ec

## Descarga

El [código de este fork](https://github.com/SENTII1337/consolemode/tree/feat/samsung-tizen-v1.7.1) está disponible en su rama Samsung Tizen. **Todavía no hay una versión binaria publicada de este fork con la integración Samsung Tizen.** Puedes seguir la [guía de compilación en Windows](docs/GUIDE.md#build-from-source-windows) (en inglés).

Las [releases del proyecto original de lippdev](https://github.com/lippdev/consolemode/releases/latest), incluidas las distribuidas por `winget install lippdev.ConsoleMode`, pertenecen al proyecto original y **no incluyen esta integración Samsung Tizen**.

El actualizador integrado sigue consultando las releases del proyecto original; instalar una de ellas sustituiría la compilación del fork por una que no contiene estos cambios Samsung.

Windows 10 u 11, más [Steam](https://store.steampowered.com/) (Big Picture), [Playnite](https://playnite.link/) o la aplicación Xbox. [RTSS](https://www.guru3d.com/files-details/rtss-rivatuner-statistics-server-download.html) es opcional, para el límite de FPS y el contador de FPS.

## Samsung Tizen

1. Para la primera configuración, enciende la TV y conecta el PC y la TV a la misma red local. En la TV activa **Encender con dispositivo móvil (Power On with Mobile)** e **IP Remote**, en Ajustes → Todos los ajustes → Conexión → Red → Configuración para expertos (los nombres pueden variar).
2. Elige la Samsung conectada como **pantalla de juego** y selecciona **Samsung Tizen (red)** en **Sistema → TV**.
3. Pulsa **Buscar televisores Samsung**: se rellenan el IP y el MAC de la conexión activa. Si aparecen varias TV, elige la tuya; también puedes introducir las direcciones manualmente.
4. Pulsa **Probar TV** y acepta la autorización en la TV. La vinculación queda guardada y cifrada para este usuario de Windows en este PC, por lo que normalmente basta con autorizar una vez.

Al iniciar otra sesión, la aplicación envía Wake-on-LAN, solicita el encendido por IP Remote, espera su confirmación y selecciona el HDMI detectado. **La imagen y el audio van por el cable HDMI; la red local solo controla la TV.** El puerto se obtiene de los datos EDID en conexiones directas a HDMI 1–4; receptores, adaptadores o datos ausentes pueden impedir la detección.

La compatibilidad depende de las funciones locales que ofrezcan el modelo y su firmware. El protocolo se ha comprobado con una **Samsung Q77D**; no se garantiza que todos los modelos Tizen permitan buscar, encender y seleccionar HDMI. Si falla la preparación, se conservan los monitores del escritorio o se restauran si ya se habían cambiado. **Este fork no apaga la Samsung al volver al PC.** [Configuración y límites](docs/GUIDE.es-ES.md#control-de-la-tv).

## Cómo funciona

1. Abre la aplicación y elige la pantalla en la que juegas. Las demás se apagan.
2. Pulsa **Jugar ahora**, o usa el acceso directo de un clic del escritorio. La primera vez en una pantalla nueva, la TV pregunta "¿Ves esta pantalla?" y, si nadie responde, todo vuelve atrás solo.
3. Sal de Big Picture o de Playnite y todo vuelve a su sitio: pantallas, audio y resolución.

¿Prefieres el sofá? Con la aplicación en la bandeja, mantén pulsado tu atajo del mando y empieza desde ahí.

Los atajos del mando los eliges tú: al principio no hay ninguno activado, el recorrido de la primera vez te enseña dónde elegirlos (Sistema → Mando). Un mismo botón no puede servir para dos acciones.

| Atajo del mando | Qué hace | Sugerido |
|---|---|---|
| Mantén tu atajo para **abrir** | Entra en el modo consola desde la bandeja | **Home** (Xbox / PS) |
| Mantén tu atajo del **menú** | Menú sobre el juego: ventanas abiertas, explorador de archivos, volumen, resolución, audio, FPS, HDR, salir | **Select + Y** (Create + △) |
| Mantén tu atajo para **volver al PC** | Volver al PC | **Start + Select** (Options + Create) |

## Volver al PC

Pulsa **Volver al PC (Back to the PC)** en Console Mode o elige **Restaurar configuración (Restore setup)** en el menú de su icono junto al reloj de Windows. Al salir de Steam Big Picture o de Playnite, la aplicación también restaura automáticamente las pantallas, el audio y la resolución.

El atajo del mando para volver al PC solo funciona si lo configuras en **Sistema → Mando**. Por ejemplo, puedes asignar **Start + Select** y mantenerlo pulsado durante un segundo; no está activado de forma predeterminada.

## Funciones

- Oculta las demás pantallas **desconectándolas**, con **pantallas negras** o por **DDC/CI**, todo con las propias API de Windows: no se incluye ninguna herramienta de terceros de pantalla o audio
- **Resolución y frecuencia de actualización** por pantalla, **HDR**, **VRR** y **límite de FPS** (RTSS) mientras juegas
- **Contador de FPS** sobre el juego (RTSS) en una tarjeta de tres tamaños: solo FPS, compacto (uso de CPU, GPU y RAM), detallado (relojes, temperatura y memoria de la GPU) o tu propia disposición
- El audio va a la TV (o a cualquier salida) y vuelve después
- [Control de la TV por la red](docs/GUIDE.es-ES.md#control-de-la-tv): Samsung Tizen con búsqueda de TV, confirmación de encendido y selección automática de HDMI; Google TV / Android TV con comandos opcionales y reposo al volver al PC
- Abre **Steam Big Picture**, **Playnite a pantalla completa** o el **modo Xbox**, y envía Steam a la bandeja al volver al PC
- **Menú de la sesión** sobre el juego: cambia o cierra las ventanas abiertas, ajusta volumen, resolución, audio, FPS y HDR, oculta el puntero del ratón o muévelo con el mando, y explora tus archivos con [ControlFS](https://github.com/nextestudios/ControlFS) y la web con [JoyChromium](https://github.com/lippdev/joychromium)
- Una interfaz al estilo de las consolas, hecha para la TV, que también funciona con ratón y teclado (pantalla completa, mandos de Xbox y PlayStation, pestañas con LB/RB, un fondo de pantalla propio o tus portadas de Steam de fondo), con un recorrido guiado la primera vez que la abres
- Automatización con los enlaces `consolemode://start` / `stop` / `menu` (Stream Deck, scripts) y una [API de control local](docs/GUIDE.es-ES.md#api-de-control-local)
- Inglés, portugués, español, alemán, francés y ruso

Las novedades de cada versión están en el [CHANGELOG.en-US.md](CHANGELOG.en-US.md) (en inglés).

## Más

- [Guía](docs/GUIDE.es-ES.md): modos y restauración, API de control, HDR/VRR/FPS, solución de problemas
- **Comentarios:** el botón junto a Ajustes en la aplicación, o [este formulario](https://github.com/lippdev/consolemode/issues/new?template=feedback.yml). Una ⭐ ayuda a que otros jugadores de sofá encuentren el proyecto.
- Las versiones todavía no están firmadas digitalmente, así que Windows SmartScreen o un antivirus pueden avisar al descargarlas; todo el código fuente está aquí.
- ¿Quieres ayudar a traducir? Consulta [docs/TRANSLATING.md](docs/TRANSLATING.md).

[GNU Affero General Public License v3.0 only](LICENSE) · [Avisos de terceros](THIRD_PARTY_NOTICES.md) · [Política de firma de código](docs/CODE_SIGNING.md)

*Esta página es una traducción del README en inglés. Si algo no coincide, la versión en inglés es la vigente.*
