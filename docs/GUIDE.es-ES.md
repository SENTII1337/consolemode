# Guía de Console Mode

Detalles que no caben en el [README](../README.es-ES.md).

[English](GUIDE.md) · [Português (Brasil)](GUIDE.pt-BR.md) · Español · [Deutsch](GUIDE.de-DE.md) · [Français](GUIDE.fr-FR.md) · [Русский](GUIDE.ru-RU.md) · [Polski](GUIDE.pl-PL.md)

## Inicio y atajos del mando

En **Inicio**, **Jugar ahora** inicia la sesión con las comprobaciones de pantalla habituales. **…** abre los ajustes de la sesión. La prueba de conexión del televisor en **Sistema → TV** solo se ejecuta cuando la solicitas. Elige una tarjeta para editar el atajo que muestra.

En perfiles nuevos el atajo del panel solo funciona durante la sesión. Tras actualizar, si el menú no tiene atajo, se ofrece la combinación una vez. Se conservan las asignaciones existentes. Cambia o elimina atajos en **Sistema → Mando**. La aplicación avisa de conflictos. **Select + X / Create + □** abre por defecto la Vista de tareas.

Tras actualizar, desactiva **Menú de la sesión fuera del modo consola** para usar el atajo solo en la sesión. Si has asignado PS o Xbox Guide a Home, selecciona **Acción del botón Home → Iniciar sesión de consola** para iniciar la sesión desde el escritorio y dejar el botón libre para Steam durante la partida.

Si Windows no detectó pantallas mientras el equipo estaba bloqueado, abre la ventana de Console Mode o intenta iniciar la sesión otra vez desde la bandeja o con el mando. La aplicación vuelve a consultar la lista vacía y conserva el televisor elegido. También puedes actualizar la lista completa en los ajustes.

### Ajustes del mando, las pantallas y la TV

- Los ajustes rápidos comprueban si hay modos de pantalla y salidas de audio disponibles. Abre cada opción para ver la lista actual. Si desconectas la TV o los auriculares, revisa el dispositivo seleccionado antes de confirmar.
- Durante la sesión, el menú comprueba RTSS en segundo plano. El contador de FPS funciona sin `rtss-cli`. Para fijar un límite se necesita una copia verificada de esta herramienta.
- Para usar una pulsación corta, asigna solo el botón **PS / Xbox Guide** a Inicio. Las demás combinaciones requieren mantener pulsados los botones. Aunque cambies el atajo, puedes desactivar la pulsación corta para restablecer el botón de la Game Bar.
- Si quitas **Jugar aquí**, elige una pantalla de juego antes de empezar. Al actualizar la lista se conservan las funciones de las demás pantallas. Si falta la unidad de Playnite portátil, vuelve a conectarla y actualiza los ajustes o elige otro lanzador.
- En el menú de Console Mode a pantalla completa puedes editar los atajos y cambiar el idioma. Vuelve al escritorio antes de reasignar las pantallas o probar la TV.
- Samsung y Android TV guardan direcciones de Wake-on-LAN distintas. Si ya usas Android TV, deja sin marcar el control de Samsung en el asistente para conservar tu configuración.

## De la biblioteca a la partida

Elige **Inicio**, **Biblioteca** o **Solo favoritos** en **Sistema → Aplicación → Página de inicio**. La configuración inicial y la recuperación tienen prioridad. El inicio directo, la bandeja y los atajos conservan su función.

Para acceder a los juegos desde la bandeja, elige **Abrir menú de Console Mode** en **Acción del botón Home** y usa el atajo Home. El atajo **Menú de la sesión** abre la superposición. Allí los botones superiores alternan entre los ajustes rápidos y el menú completo.

1. Abre **Biblioteca** con un botón superior del mando. Se leen los manifiestos locales de Steam y se muestran seis juegos por página. Se conservan hasta 12 carátulas en memoria. Actualiza la lista si mueves o desinstalas juegos. Puedes jugar sin carátula.
2. Usa **Añadir juego (.exe, .url)** para añadir un programa de confianza o un acceso directo de Steam o [Playnite](https://api.playnite.link/docs/manual/advanced/cmdlineArguments.html). Se extrae el identificador, se ignora el icono y se rechazan comandos adicionales. Tras enviar la solicitud a Playnite, el estado del juego se desconoce.
3. Pulsa **X / □** o **Ctrl+F** para buscar con el teclado en pantalla. En **Sistema** el resultado lleva al ajuste. Usa la estrella o **☰ / Options** para marcar favoritos. Ordena por nombre, actividad reciente o favoritos.
4. Elige un juego con **A / ✕** y confirma la imagen si se solicita. Steam puede tardar en confirmar el inicio. Si el lanzador deja de responder, vuelve desde el menú de sesión o la bandeja.

### Perfiles e historial local

En el engranaje de una ficha de Steam o de un programa local, configura resolución, frecuencia, HDR, salida de audio y límite de RTSS según estén disponibles. **Usar el valor de la sesión** conserva el valor de la sesión para ese campo. **Restablecer** borra el borrador. Guarda para aplicar los cambios en futuros inicios. Si el lanzador abre otro proceso, puede que solo admita argumentos. Los argumentos sustituyen a los habituales al iniciar desde la biblioteca. Se guardan en texto sin cifrar, así que evita contraseñas y claves. [El juego de Steam debe admitirlos](https://partner.steamgames.com/doc/api/ISteamApps?language=english#GetLaunchCommandLine).

El registro está desactivado por defecto. Actívalo y guarda en **Biblioteca → Historial de juego**. El PC guarda hasta 100 sesiones terminadas. Solo se cuentan intervalos confirmados. Las medias de CPU y GPU del sistema aparecen cuando la superposición de RTSS aporta muestras. Al desactivarlo se conservan los datos. Borra una entrada o todas sin afectar al historial de Steam.

### Ajustes rápidos y recuperación

- **LB / RB**, **L1 / R1** o **F2** alternan entre los ajustes rápidos y el menú completo de la sesión. Las ventanas están en el menú completo. Usa el engranaje de la ficha de la biblioteca para editar el perfil del juego.
- En la prueba del mando, pulsa un botón para identificar el dispositivo activo y comprueba los conflictos entre atajos. La batería y la conexión pueden ser desconocidas. Tras reconectar, suelta los botones antes de usar un atajo.
- En **Sistema → Extras opcionales**, **Plan de energía de la sesión** usa temporalmente un plan existente. Esta función experimental está desactivada por defecto. La restauración respeta cambios manuales posteriores del plan o del límite en RTSS.
- Cancela la preparación con **B / ○** o **Esc**. Usa **Ctrl+Alt+Mayús+R** en caso de emergencia. Si el atajo está ocupado, elige **Restaurar pantallas** en la bandeja. Reconecta las pantallas y vuelve a intentarlo. En **Sistema → Acceso directo, ayuda y datos**, selecciona **Guardar diagnóstico en un archivo de texto**. El informe local incluye hasta 50 líneas de registro y oculta credenciales reconocidas y nombres de perfil en las rutas. Revísalo antes de compartirlo.

## Abrir primero el menú y después jugar en la TV

1. Si quieres abrir Inicio a pantalla completa, asigna un atajo independiente en **Sistema → Mando** y elige **Abrir menú de Console Mode** como acción del botón Home.
2. Por defecto, PS / Xbox Guide queda libre para Steam durante la partida. Si lo asignas, **Guide button focuses Steam** también puede abrir Steam. Cambia la combinación si responden ambos.
3. En Inicio, elige **Menú de Console Mode** como iniciador y pulsa **Jugar ahora**. La aplicación prepara la TV y mueve su propio menú a pantalla completa en ella, sin abrir todavía un iniciador externo.
4. Elige Steam Big Picture, Playnite, Xbox o una aplicación y pulsa **Abrir iniciador seleccionado**. Cerrar Big Picture, Playnite o la aplicación observada vuelve al menú de Console Mode en la TV y mantiene la sesión activa.

**Volver al PC** restaura el escritorio y devuelve la ventana de Console Mode a su estado anterior. Elegir directamente Steam, Playnite u otro iniciador antes de **Jugar ahora** mantiene el inicio directo original; abrir primero el menú es opcional.

Con la acción Home configurada para mostrar el menú y su atajo definido, cerrar la ventana principal con **X** mantiene Console Mode en la bandeja para que PS / Xbox pueda abrirla de nuevo. **Salir** en el menú de la bandeja cierra la aplicación por completo.

## RDR2 en la TV y vuelta al juego

Cuando Windows confirma la pantalla, Console Mode ajusta automáticamente la resolución y la frecuencia en el archivo `system.xml` existente y válido de RDR2 antes de abrir el lanzador. También funciona al iniciar el juego después desde Big Picture. Conserva la calidad gráfica, la API de renderizado y el modo de ventana. Si falta el archivo, no se puede leer o el juego ya está abierto, la sesión continúa sin el ajuste.

Mantén **Create + △** o **View/Select + Y** durante **1 segundo** para abrir el panel compacto. Suelta y repite para cerrarlo. **○ / B / Esc** retrocede un nivel y, en la raíz, devuelve el foco a la ventana anterior del juego si sigue abierta. La sesión continúa.

Antes de escribir se guardan los valores originales. Al volver al PC o recuperar la sesión, solo se restauran los campos que conservan los valores aplicados. Si el juego sigue abierto, la restauración espera a que se cierre, incluso tras reiniciar la aplicación. El perfil del juego puede cambiar el modo más tarde.

El juego o Steam también pueden recibir los botones. Si se detecta la superposición de Steam en primer plano, el panel no se abre. No se garantiza el control exclusivo, la pausa ni la visibilidad en pantalla completa exclusiva. Prueba el modo sin bordes u otro atajo.

El archivo independiente y en inglés [Toggle-UAC.bat](../build/Toggle-UAC.bat) sigue siendo una herramienta manual con **Disable UAC**, **Enable UAC** y **Exit**. Requiere permiso de administrador y cambia `EnableLUA` en todo Windows; desactivarlo reduce la protección y requiere reinicio manual. Las opciones del instalador usan su propio auxiliar solo tras una selección explícita.

## Notificaciones de Windows y ajustes opcionales del instalador

**Silenciar notificaciones al jugar** está activado por defecto en los ajustes de Sistema. En versiones compatibles de Windows, el modo silencioso empieza después de preparar la pantalla de juego y confirmar su imagen. Al volver al PC se restaura el estado anterior; la recuperación también trata sesiones interrumpidas. Se conserva un perfil de notificaciones diferente elegido manualmente durante la sesión. Las alarmas de Windows pueden seguir apareciendo.

El instalador ofrece dos opciones separadas y desmarcadas: ocultar preguntas de acceso del firewall en redes privadas/públicas y desactivar UAC en todo Windows. Solo las opciones elegidas expresamente solicitan una autorización de administrador conjunta. No se recuerdan al reinstalar y las actualizaciones silenciosas siempre las omiten. Ocultar preguntas mantiene el firewall y sus reglas, sin conceder acceso a la red. Desactivar UAC reduce la protección y requiere reinicio manual. El instalador nunca fuerza un reinicio; desinstalar Console Mode conserva estos ajustes de Windows.

## Modos y restauración

La tabla siguiente describe los inicios directos. Con **Menú de Console Mode**, cerrar un iniciador vuelve al menú nativo en la TV; usa **Volver al PC** para restaurar el escritorio.

| Modo | Al salir |
|------|---------|
| **Steam Big Picture** | Restauración automática (la aplicación sigue en la bandeja) |
| **Playnite a pantalla completa** | Restauración automática (la aplicación sigue en la bandeja) |
| **Modo Xbox** | Manual: usa *Restaurar ahora*, el menú de la bandeja o vuelve a abrir la ventana |
| **Aplicación personalizada** | Restauración automática cuando se cierra la aplicación (o el proceso que elegiste vigilar) |

Si hay varios procesos posibles, indica el nombre del ejecutable del juego como proceso a vigilar. Console Mode solo mueve una ventana identificada y limita la búsqueda automática del programa iniciado por el lanzador. Puedes volver desde el menú de sesión o la bandeja.

Tras una interrupción, Console Mode intenta restaurar las pantallas, el audio, los ajustes de RTSS, los iconos y el puntero al volver a abrirse, incluso al iniciar sesión en Windows. Si no puede confirmar las pantallas del escritorio, evita poner el televisor en espera o cambiar la entrada. La copia se conserva tras dos intentos automáticos. Vuelve a conectar los dispositivos y elige **Restaurar pantallas** en la bandeja para reintentarlo.

Si el cambio de equipo es permanente, inicia una sesión en la ventana principal y elige **Usar el escritorio actual**. La aplicación archiva los archivos anteriores en la subcarpeta `recovery-…` de la carpeta de datos y pide confirmar la nueva pantalla de juego. El inicio automático no toma esta decisión.

También puedes restaurar en cualquier momento desde la bandeja (*Restaurar pantallas* / *Mostrar ventana*). Con las pantallas negras, **ESC** quita las cortinas.

Al usar las pantallas negras, la aplicación comprueba la posición de los monitores tras cambiar la resolución y el HDR. Si una ventana negra pudiera cubrir la pantalla de juego o Windows no pudiera crearla, Console Mode cancela el inicio e intenta restaurar el escritorio.

En el menú completo, **Volver al PC** restaura el escritorio. **Salir de Console Mode** también cierra la aplicación. **Y / △** o **F1** abre la guía.

Si el televisor se desconecta **durante la sesión**, abre el menú en la pantalla disponible y vuelve al PC. Para cambiar la resolución o el HDR, vuelve a conectar la pantalla de juego y abre de nuevo el menú.

Fuera de la sesión, activa el atajo en **Sistema → Mando** o abre el menú desde la bandeja o con `consolemode://menu`. La vista previa usa la pantalla de juego activa o la principal. Los cambios de pantalla y audio se mantienen. Los controles de FPS requieren una sesión.

Al volver al menú integrado de Console Mode, la aplicación comprueba la ubicación actual de la pantalla de juego. Si el televisor no está disponible, el menú de sesión se abre en la pantalla principal para que puedas volver al escritorio. Vuelve a conectar el televisor y abre de nuevo el menú para ajustar la resolución y el HDR.

El **atajo de la vista de tareas** hace desde el mando lo que hace Win + Tab: abre la vista de tareas de Windows con todas las ventanas abiertas, dentro o fuera de una sesión. Con ella abierta, la cruceta o el joystick izquierdo eligen la ventana (mantener repite), **A** la abre y **B** cierra la vista; el atajo otra vez también la cierra. Viene activado con **Select + X**; cámbialo o desactívalo en **Sistema → Mando → Atajo del mando para la vista de tareas** (el botón Xbox solo también sirve, mantenido, si no es el atajo para abrir Console Mode). Las tres primeras veces, un aviso muestra los botones antes de que se abra la vista, porque nada aparece encima de ella. Con un mando de Xbox, la selección la mueve el propio Windows; con uno de PlayStation, que Windows no entiende ahí, lo hace Console Mode (desactiva **Moverse por la vista de tareas con un mando de PlayStation** si usas DS4Windows o Steam Input y los movimientos se repiten).

## La interfaz

Console Mode tiene una sola interfaz, hecha como la de una consola: ocupa toda la pantalla y funciona con un mando de Xbox o PlayStation, el ratón o el teclado (haz clic en una pestaña o usa Re Pág / Av Pág; Intro y Esc hacen de A y B). La primera vez que la abres, un recorrido guiado pasa por las pestañas, los lanzadores, el botón de jugar, las pantallas, los ajustes rápidos y los atajos del mando; cada parada avanza sola cuando ha habido tiempo de leerla (la barra bajo la tarjeta muestra cuánto falta), **A** avanza al momento y **B** lo salta. Para volver a verlo: **Sistema → Aplicación → Tutorial**. Mientras carga, la aplicación muestra una apertura con el logotipo y un sonido de entrada; cualquier botón la salta, de vez en cuando, por sorpresa, es una inspirada en la Xbox 360 o en la PS4, con el sonido de la consola; **Sistema → Aplicación** elige un estilo (lo que acaba con las sorpresas), la muestra al momento y desactiva la apertura o solo su sonido.

En **Sistema → Mando**, elige el diseño de botones: **Automático**, **Xbox** o **PlayStation**. La vista previa y las etiquetas de los atajos siguen esa elección, que se guarda al cerrar la aplicación. Esto solo cambia los símbolos que se muestran; las entradas del mando mantienen su asignación.

La pestaña **Sistema** reúne todos los ajustes, incluidos los atajos del mando, Playnite, control de la TV, el FPS personalizado, el diseño del contador de FPS, los argumentos de la aplicación personalizada, el informe de diagnóstico y la carpeta de datos. Los valores se mantienen al reiniciar la aplicación.

Abre la acción del atajo que quieras configurar, elige **Definir** o **Cambiar**, mantén la combinación deseada en un mando y suelta los botones. **Quitar** desactiva ese atajo. Durante la captura, los botones del mando no navegan por la interfaz; usa **Cancelar** o **Esc** para detener la captura. Fuera de la captura, **B** sale del editor. Los campos de dirección y de FPS personalizado aceptan el teclado.

Al volver de Big Picture, **Enviar Steam a la bandeja al volver al PC** cierra la ventana del cliente y deja Steam en marcha. Con la opción desactivada, el cliente de escritorio se queda abierto. Las ventanas de Steam no se tocan si hay un juego en marcha o si no se puede comprobar su estado.

Cambiar la pantalla principal puede hacer que Windows reordene los iconos del escritorio. **Devolver los iconos del escritorio a su sitio** (activado por defecto) guarda su posición antes de la sesión y los vuelve a colocar después de restaurar el escritorio. No hace nada si **Organizar iconos automáticamente** está activado en el escritorio, porque entonces Windows los coloca por sí mismo. **Ocultar los iconos del escritorio en la sesión** (desactivado por defecto) los oculta mientras dura la sesión, para un aspecto limpio de consola, y los vuelve a mostrar al volver al PC; si ya estaban ocultos, siguen así, y una sesión interrumpida los muestra de nuevo al abrir la aplicación.

**Apartar el puntero del ratón** (activado por defecto): cuando el iniciador aparece en la TV, el puntero va a la esquina inferior derecha de la pantalla de juego, y otra vez unos segundos después, porque Steam lo vuelve a centrar al abrir Big Picture. Al volver al PC, vuelve a donde estaba. Ocultar el puntero del todo sigue siendo una opción del menú de la sesión.

**Despertar el PC con el mando** consulta los dispositivos que ofrece Windows al abrir los ajustes del mando. Elige uno y acepta la solicitud de Windows. La aplicación vuelve a leer el estado. Prueba la suspensión y consulta `powercfg /lastwake`. Un resultado vacío no es concluyente. Esta función es independiente de Wake-on-LAN del televisor, la hibernación y el encendido del PC.

Los **perfiles por juego** dan a cada juego de Steam su propia resolución, HDR, límite de FPS y salida de audio. Con el juego en marcha, abre el menú de la sesión y elige **Perfil del juego → Guardar los ajustes actuales para…**: se guarda lo que usa la pantalla de juego en ese momento. La próxima vez que ese juego se abra durante una sesión, Console Mode aplica el perfil y, cuando el juego se cierra, la pantalla vuelve a estar como antes. El juego se detecta a través de Steam, tanto si se abre desde Big Picture como desde Playnite o la aplicación Xbox. Los perfiles guardados aparecen en Sistema → Al entrar en modo consola → **Perfiles por juego**, donde puedes borrarlos.

Para un juego fuera de Steam, añade el `.exe` o el lanzador como **Aplicación personalizada**. Por ejemplo, añade Epic Games Launcher e indica en **Proceso que vigilar** el nombre del ejecutable del juego, como `Juego.exe`. Abre esa ficha, inicia el juego y guarda el perfil desde el menú de sesión. Windows debe poder identificar un único proceso y acceder a él. El perfil sigue la ruta completa del ejecutable. Los juegos que lo comparten usan el mismo perfil. Si cambias el juego de carpeta, vuelve a guardar el perfil. Un juego detectado por Steam tiene prioridad. Cerrar el juego te devuelve al menú nativo o al PC aunque el lanzador siga abierto.

El perfil solo restaura las opciones que incluye y cuyo valor original estaba disponible. Por ejemplo, con un perfil solo de FPS, al cerrar el juego se conserva el cambio manual de la salida de audio. Si el juego fue el primero en fijar un límite de RTSS en la sesión, al salir se restauran los ajustes globales anteriores del limitador.

## API de control local

Tras la configuración inicial, `consolemode://menu` abre la vista previa en el escritorio aunque la aplicación esté cerrada. La configuración inicial y los avisos de recuperación tienen prioridad. El menú de sesión también está disponible en la bandeja del sistema. Si durante la carga se pide iniciar y detener, prevalece detener.

Los enlaces `consolemode://` se lanzan sin esperar respuesta. Las herramientas que necesitan una respuesta (un agente de control remoto que funciona como servicio de Windows, un plugin de Stream Deck que muestra si el modo consola está activo) pueden usar la canalización con nombre (named pipe) `\\.\pipe\ConsoleMode.Control.<SID>.<SessionId>` mientras la aplicación está abierta: envía una línea JSON y recibe otra.

```
→ {"cmd":"status"}          // or "start", "stop", "show"
← {"ok":true,"active":true,"restoring":false,"mode":"xboxMode","version":"1.5.0"}
```

Envía en cinco segundos una línea UTF-8 de hasta 4096 bytes con un único campo `cmd`. Se admiten hasta ocho clientes locales simultáneos del usuario conectado o de LocalSystem. `status` solo consulta el estado. `start`, `stop` y `show` ejecutan las acciones habituales de la aplicación. Si la operación falla, la respuesta incluye `ok:false` y `error`. Si aparece `restorePending:true`, comprueba la aplicación antes de iniciar otra sesión.

## Configuración inicial e idioma polaco

La primera apertura interactiva muestra un asistente de tres pasos: TV, pantalla y modo de vídeo, e iniciador con prueba de la TV. El escritorio de Windows solo cambia al iniciar una sesión. Puedes repetirlo desde **Sistema → Aplicación → Configuración inicial**.

La aplicación y el instalador incluyen **Polski**. Se selecciona automáticamente con Windows en polaco o al elegirlo en el instalador, y también desde **Sistema → Aplicación → Idioma**. Ahora hay siete idiomas disponibles.

## Control de la TV

Sistema → **TV** puede activar una TV compatible y seleccionar el HDMI del PC. **No controlarla** no envía nada. Antes de encender la TV al iniciar la sesión, Console Mode guarda la disposición de las pantallas y las salidas de audio predeterminadas para poder deshacer los cambios que hace Windows al conectar el HDMI. Un fallo al preparar Samsung cancela el inicio y activa la restauración. De forma predeterminada, la TV Samsung sigue encendida. Los fallos del control de Android TV no bloquean el inicio. Android TV también puede ejecutar un comando y entrar en reposo tras restaurar el escritorio.

La mayoría de las tarjetas gráficas de PC no envían HDMI-CEC, por lo que estas integraciones usan la red local. La imagen y el audio siguen pasando por el cable HDMI del PC.

### Samsung Tizen (red)

La integración está dirigida a TV Samsung Tizen que ofrecen la interfaz local IP Remote. La búsqueda, vinculación, encendido y los comandos HDMI se han comprobado con una **Q77D**; no se garantiza la compatibilidad con todos los modelos o versiones de firmware Tizen.

1. Enciende la TV y conéctala a la misma red local que el PC. Activa **Encender con dispositivo móvil** e **IP Remote** en **Ajustes → Todos los ajustes → Conexión → Red → Configuración para expertos** (los nombres pueden variar).
2. Selecciona **Samsung Tizen (red)** y pulsa **Buscar televisores Samsung**. Una sola TV se selecciona automáticamente; si hay varias, elige la tuya. La aplicación guarda el IP y el MAC de la conexión activa. Ethernet y Wi-Fi tienen MAC diferentes. También puedes introducir las direcciones manualmente. Una TV en espera puede no responder; si no se encuentra ninguna, se conservan los datos guardados. Iniciar o probar sin MAC también inicia la búsqueda.
3. Elige la Samsung conectada como **pantalla de juego**. La aplicación lee el puerto HDMI de los datos EDID de la pantalla en conexiones directas a **HDMI 1–4**. Los receptores, adaptadores, datos ausentes u otra pantalla seleccionada pueden impedir la detección; no se adivina la entrada.
4. Pulsa **Probar TV** y acepta la autorización en la TV. La vinculación se guarda localmente, cifrada para el usuario de Windows de este PC. Copiar los datos a otro usuario o PC puede requerir una nueva vinculación.

En los siguientes inicios, la aplicación envía Wake-on-LAN, usa la vinculación guardada para solicitar **encender**, espera a que la TV confirme que está encendida y selecciona y confirma el HDMI detectado. Un valor HDMI guardado no confirma que la TV se haya activado. El lanzador solo se inicia cuando Windows también confirma un modo de vídeo activo, área de escritorio y la pantalla de juego como principal. Un fallo detiene el inicio o restaura el escritorio si ya se habían cambiado las pantallas.

Si la TV en espera desaparece de Windows, se mantienen la pantalla y el modo guardados. Con el control de la TV activado, la aplicación espera a que vuelva ese dispositivo al encenderlo. En caso contrario, vuelve a conectarlo y actualiza los ajustes y dispositivos o elige otra pantalla. Windows aún debe confirmar los modos marcados como guardados.

Elige 3840 × 2160 a 120 Hz solo si Windows y la TV ofrecen ese modo. Con datos precisos del controlador, 59,94 y 60 Hz se distinguen. Un ajuste antiguo de 120 Hz enteros puede aceptar una lectura de 119 Hz. Si se mantienen 60 Hz, la prueba falla. Confirma la imagen en 15 segundos o la aplicación intentará deshacer el cambio. Vuelve a conectar la pantalla original si queda pendiente la recuperación.

Para **solo encender**, deja vacía la dirección de la Samsung y conserva el MAC: solo se envía Wake-on-LAN y la prueba confirma el envío, no la respuesta de la TV. Este modo no selecciona HDMI ni pone la TV en reposo. La TV debe seguir conectada a la corriente. Los modelos sin los comandos IP Remote necesarios pueden usar este modo si admiten Wake-on-LAN.

Si DHCP cambia la dirección de la TV, la aplicación puede buscar y recuperar la misma TV por su identidad guardada o MAC activo. Conserva la vinculación al cambiar el IP y no sustituye silenciosamente la TV por otra. Hay que comprobar esta recuperación en cada red y modelo. Introduce la dirección IPv4 privada del televisor con cuatro números separados por puntos. Si hay varias coincidencias, vuelve a seleccionar el televisor en los ajustes antes de reintentarlo.

Para cada TV identificada, ajusta **Intentos de activación por red** de 1 a 5 envíos Wake-on-LAN. **Espera por etapa de encendido y HDMI** permite usar el tiempo automático o entre 5 y 60 segundos por comprobación de encendido y entrada. Si falta EDID, elige HDMI 1–4 en **Entrada del PC en este televisor**. Prueba la TV y consulta la última etapa indicada. El envío del paquete por sí solo no confirma la imagen.

**Reposo tras encendido confirmado** es experimental y está desactivado por defecto. La TV debe indicar que está apagada, aceptar la orden de encendido de la sesión, indicar que está encendida y confirmar HDMI. Tras restaurar el escritorio en otra pantalla, se verifican de nuevo identidad, certificado y entrada. Una prueba, un simple envío Wake-on-LAN, una TV ya encendida, un cambio de fuente o una recuperación tras una interrupción dejan la TV encendida. Comprueba la compatibilidad con el firmware de tu Q77D.

### Google TV / Android TV

TCL, Sony, Hisense, Philips y otras TV con Google TV o Android TV, mediante ADB (el protocolo de depuración de Android). No hay que instalar nada en el PC.

1. En la TV: **Ajustes → Sistema → Información**, pulsa 7 veces **Compilación del SO de Android TV** (Android TV OS build) para desbloquear las Opciones de desarrollador.
2. **Ajustes → Sistema → Opciones de desarrollador**: activa **Depuración USB** (en algunas TV, **Depuración por red** / **ADB por red**).
3. En Console Mode, elige *Google TV / Android TV (red)*, escribe la IP de la TV (Ajustes → Red en la TV; resérvala en el router) y la entrada HDMI que usa el PC.
4. Pulsa **Probar ahora**. La TV pregunta "¿Permitir depuración desde este ordenador?": marca **Permitir siempre** y pulsa **Permitir**.

La clave ADB del PC se guarda cifrada para tu usuario de Windows (DPAPI), así que la TV solo pregunta una vez. Si copias la carpeta de datos a otro usuario de Windows o a otro PC, la clave no se puede leer allí: la aplicación crea una nueva y la TV vuelve a preguntar "¿Permitir depuración?".

Para encenderla se usa la tecla de activación de Android y después la tecla **HDMI 1-4**. Si tu TV ignora esa tecla, rellena **Comando de la entrada (avanzado)** con cualquier comando de shell de Android que abra la entrada del PC. Si la TV se desconecta de la red en reposo, rellena su **Dirección MAC** para que la aplicación envíe antes Wake-on-LAN (la opción de la TV "Activar por red" / "Activar por Wi-Fi" (Wake on network / Wake on Wi-Fi) tiene que estar activada).

Cuando vuelve el escritorio, el **Comando al volver al PC** (opcional) se envía primero a la TV, por ejemplo `input keyevent 3` para su pantalla de inicio o el comando de otra entrada; después, el reposo, si está activado.

La "Depuración inalámbrica" con código de emparejamiento (móviles con Android 11 o posterior) es otro protocolo, envuelto en TLS, y no es compatible: usa la depuración USB / por red.

## Extras opcionales

Activa **Sistema → Extras opcionales → Modo de bajo consumo de recursos** para liberar las portadas de Inicio, el fondo personalizado y los iconos de los mosaicos cuando la ventana principal pierda el foco durante la sesión. Las imágenes se recargan al volver. Tras el primer segundo, los datos del equipo en el contador se actualizan cada 3 s. La batería del mando se comprueba cada minuto al jugar y cada 30 s con un menú en primer plano. Los FPS, el tiempo de fotograma y los atajos mantienen su ritmo habitual. La opción viene desactivada.

### HDR

Antes de cambiar HDR en la sesión, Console Mode guarda el estado inicial y la ruta del dispositivo en `hdr_backup.json`. Si falta la pantalla tras un cierre inesperado, vuelve a conectarla y elige **Restaurar pantallas** en la bandeja. Usa el modo extendido si hay pantallas duplicadas con el mismo origen para identificar el destino.

Activa el HDR en la pantalla de juego mientras el modo consola está activo. Se vuelve a desactivar (o a su estado anterior) al salir.

### VRR

Antes de activar VRR en Windows, Console Mode guarda el estado anterior en `vrr_backup.json`. Al salir o volver a abrir la aplicación, restaura esa preferencia sin alterar otros cambios de DirectX. Si VRR ya estaba activado, lo deja como está.

Console Mode puede activar o desactivar el ajuste de optimización de VRR de Windows. Para mejores resultados, activa también VRR / G-SYNC / FreeSync en el **panel de control de la GPU** (NVIDIA o AMD).

### Límite de FPS (RTSS)

En **Sistema → Extras opcionales**, detecta RTSS o confirma su instalación con WinGet. Si falla, puedes abrir Guru3D. Tras instalarlo manualmente, elige **Volver a comprobar** o busca el archivo firmado `RTSS.exe`. Sin `rtss-cli`, el contador sigue disponible, pero el límite de FPS queda desactivado.

Antes de empezar, elige **Sesión → Límite de FPS → Personalizado**, introduce un número entero positivo y pulsa **Guardar**. Cancelar conserva el valor anterior. En el perfil del juego, **Usar el valor de la sesión** aplica el límite de la sesión. **Sin límite** desactiva el limitador de RTSS mientras juegas.

Si WinGet tarda más de cinco minutos, los ajustes vuelven a estar disponibles. Finaliza o cancela la instalación y elige **Volver a comprobar**. Mientras WinGet esté activo, la comprobación no inicia otra instalación ni ofrece otra descarga.

Console Mode verifica `rtss-cli` antes de ejecutarlo. Reinicia la aplicación para reparar una copia dañada con el archivo incluido en el paquete. La copia anterior queda en la carpeta `tools` con `.bak-` en el nombre.

Si fallan dos escrituras consecutivas en la superposición de RTSS, Console Mode pausa las lecturas de CPU y GPU. Comprueba si hay espacio disponible a intervalos de hasta diez segundos. Las lecturas se reanudan automáticamente cuando se consigue escribir de nuevo.

Si el límite no se restaura, revisa RTSS y elige **Restaurar pantallas** en la bandeja. Console Mode conserva `backup_rtss_fps.json` hasta confirmar el límite y si el limitador estaba activado. Lo vuelve a intentar al iniciar la aplicación.

Limita la tasa de fotogramas global mientras el modo consola está en marcha (útil en una TV de 60 Hz). Requiere RTSS instalado y en ejecución. El límite anterior se restaura al salir.

## Limitaciones

- Las configuraciones con varios monitores varían; en algunos equipos la restauración puede necesitar un segundo intento desde la bandeja
- El modo Xbox no detecta cuándo termina la pantalla completa: restaura a mano
- El límite de FPS es global (limitación de RTSS), no por pantalla
- La versión WinUI 3 de momento requiere Windows para compilar (`net8.0-windows`)

## Solución de problemas

### No se han podido leer los ajustes

Si `config.json` está dañado, la aplicación intenta cargar la copia anterior de `config.json.bak`. Revisa y confirma de nuevo la pantalla de juego. Al guardar, se conserva el archivo dañado como `config.json.invalid-…`. Si fallan las dos copias, revisa los valores predeterminados antes de guardar. Si el archivo está bloqueado, cierra el otro editor y vuelve a cargar los ajustes. El inicio automático con ajustes recuperados abre la ventana principal para revisarlos. Comprueba la pantalla y el iniciador, luego inicia la sesión manualmente o vuelve a cargar el archivo corregido.

Si otro programa modifica o elimina `config.json`, Console Mode cancela el siguiente guardado y respeta los cambios. Fuera de una sesión, elige **Sistema → Pantalla de juego → Actualizar ajustes y dispositivos** para volver a leer el archivo y comprobar las pantallas, salidas de audio y lanzadores. El archivo admite hasta 8 MiB.

### La disposición del escritorio no se restauró

Abre el menú de la bandeja y elige **Restaurar pantallas**. Si la disposición sigue sin estar bien, vuelve a elegir **Restaurar pantallas** cuando Windows termine de aplicar el cambio de monitores. También puedes volver a abrir la ventana desde la bandeja y restaurar a mano.

### El audio se quedó en la salida anterior

Comprueba que la salida deseada esté disponible en Windows. Console Mode mantiene la selección de HDMI con el televisor apagado y vuelve a intentarlo durante la sesión. El cambio automático da prioridad a las salidas recién activadas. Tras diez segundos también puede usar una salida ya activa con el nombre de la pantalla de juego.

Antes de activar el televisor, Console Mode guarda por separado las salidas predeterminadas de Windows para consola, multimedia y llamadas. Si desconectaste un dispositivo anterior, vuelve a conectarlo y restaura la configuración desde la bandeja del sistema.

La selección automática del audio del televisor omite las salidas identificadas por su nombre como altavoces del mando. Para escuchar a través del mando, elige su salida de audio manualmente.

### El mando aparece pero no hace nada (DualSense / DualShock)

En **Probar mando**, pulsa Create y después △ en el mismo mando. Compara HID nativo y XInput. **0x0020** indica Create/Select y **0x8020** indica ambos botones. Si una fuente solo muestra **0x8000**, prueba otra combinación. Inicia la aplicación con `CONSOLEMODE_CONTROLLER_TRACE=1` para registrar cambios al asignar atajos y jugar. Los atajos globales se suspenden durante la prueba.

### El HDR o el VRR no cambiaron

Confirma que la pantalla de juego admite la función y que el HDR está activado en Windows. Para el VRR, activa también G-SYNC o FreeSync en el panel de control de la GPU cuando corresponda.

## Compilar desde el código fuente (Windows)

Esta sección solo está en inglés: [GUIDE.md#build-from-source-windows](GUIDE.md#build-from-source-windows).

En Windows, `build/Publish-ConsoleMode.ps1 -Target All` genera `dist/ConsoleMode-Portable-x64.exe` y `dist/ConsoleMode-Setup-x64.exe`, con sus componentes incluidos y sin exigir runtimes .NET o Windows App SDK al usuario. El portable extrae los componentes localmente en el primer inicio y guarda la configuración junto al EXE; el instalador usa `%LOCALAPPDATA%\ConsoleMode`. Para compilar hacen falta el SDK .NET e Inno Setup; los parámetros opcionales `-DotnetPath` e `-InnoSetupCompiler` permiten indicar herramientas locales. Se generan archivos locales, no una release publicada. El actualizador consulta el fork [SENTII1337/consolemode](https://github.com/SENTII1337/consolemode/releases).

La compilación local también genera `dist/ConsoleMode-Portable-x64.zip`. Con `-Target PortableZip` puedes crear solo el ZIP sin Inno Setup. Extrae el archivo completo y abre `ConsoleMode.exe` en la carpeta de la versión. El actualizador abre la página de versiones de este fork. Para actualizar, termina la sesión, cierra la aplicación, extrae la nueva versión en otra carpeta y copia allí `ConsoleMode_Data` antes de abrirla. Conserva la carpeta anterior hasta comprobar la configuración.

Las versiones estables solo ofrecen betas y versiones candidatas si activas las versiones de prueba. El actualizador comprueba la marca de versión preliminar en GitHub y el sufijo de la versión. Las instalaciones anteriores con el sufijo Samsung pueden recibir una versión estable más reciente.

*Esta página es una traducción de la guía en inglés. Si algo no coincide, la versión en inglés es la vigente.*

## Inicio y tareas en segundo plano

Si Console Mode se inicia en la bandeja del sistema, carga la pantalla de inicio la primera vez que abres la ventana principal. Puedes usar el menú de sesión sin cargar la pantalla de inicio.

La lectura del mando reutiliza sus búferes. La actualización de pantallas comparte la enumeración de modos y solo escribe la caché opcional cuando cambia. El fondo se carga al mostrar la ventana principal; la capacidad de despertar con el mando se consulta al abrir Sistema → Mando y después de activarla. Se mantienen los intervalos de lectura y la recuperación de pantallas. La selección del mando usa búferes preparados sin asignaciones por consulta. Las búsquedas repetidas reutilizan los datos Steam sin cambios y siguen comprobando ejecutables no disponibles.

## Mandos, lanzadores y sesiones Windows en la compilación del código

En Sistema, importa un acceso directo de juego existente (.lnk). Se guardan el EXE, los argumentos y la carpeta de trabajo. Un acceso de Galaxy conserva su comando original. Comprueba la nube y los mods de cada juego. No se añaden automáticamente argumentos para omitir el lanzador.

El interruptor del ratón con mando actúa solo en el lanzador elegido, REDlauncher en la carpeta del juego o la instalación estándar de CDPR del usuario. La entrada se pausa cuando el juego u otra ventana recibe el foco. El menú de sesión conserva el ratón manual.

Durante una sesión de consola con Steam Big Picture, el ratón automático también admite las ediciones Steam instaladas de Cyberpunk 2077 y The Witcher 3 y accesos GOG/Galaxy compatibles añadidos a Steam. La opción está en Sistema → Mando. Solo se consulta la cuenta Steam activa y el juego en ejecución. Desactívala si Steam Input ya controla el ratón.

Un único mando Xbox o PlayStation controla el cursor. Suelta los botones y las palancas después de abrir el menú o reconectar el mando. PS / Guide permanece en Steam durante sus sesiones. Console Mode usa un atajo de sesión independiente y configurable.

La canalización local de la compilación del código se llama `ConsoleMode.Control.<SID>.<SessionId>`. Usa el SID del usuario Windows deseado y el identificador de sesión de la aplicación. Los servicios deben indicar esa sesión explícitamente. Las órdenes que cambian el estado devuelven `session_inactive` cuando la sesión está bloqueada o desconectada. La versión portable del código guarda datos en `ConsoleMode_Data/users/<SID>`. Los originales se conservan y la migración solo importa archivos del usuario Windows actual.

El [componente opcional de inicio con mando](../tools/ConsoleMode.ControllerAccess/README.md) superó las pruebas de contraseña y desbloqueo con PIN en una VM Windows aislada. La palanca y la cruceta mantenida mueven el cursor, A / ✕ hace clic, Menu / Options abre el teclado de Windows y B / ○ vuelve. La aplicación principal no lo instala. El USB/Bluetooth nativo antes del inicio y otros equipos requieren las [pruebas manuales](TESTING.md).

Si la carpeta portable no permite proteger el acceso, la compilación del código usa una carpeta por copia en `%LOCALAPPDATA%/ConsoleModePortable`. La aplicación muestra la carpeta de datos real. Los originales compartidos no se eliminan.


**Gestos del botón PS / Guide.** Una pulsación abre Steam Big Picture en el escritorio o mantiene la superposición de Steam en el juego. Dos pulsaciones muestran Console Mode. Mantén 5 segundos para su superposición. Las combinaciones conservan sus acciones.
