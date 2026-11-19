# TimeSplitters-4-Recomp

Launcher portátil para Windows de 64 bits, escrito en C# y WPF. La interfaz utiliza las imágenes suministradas para este proyecto y ofrece importación, verificación SHA-256, selección de compilaciones, actualizaciones y acceso a los controles y registros.

## Contenido del repositorio

Este repositorio contiene el código C#/WPF del launcher, sus recursos de interfaz y los scripts de importación, empaquetado y actualización. No pretende reconstruir la recompilación nativa del juego: el ejecutable del runtime se compila y distribuye por separado. Para compilar el launcher no necesitas el código ni los archivos de la demo; para jugar, cada usuario debe importar su copia y preparar el audio.

## Iniciar

Compila con Windows PowerShell y .NET Framework 4.8, disponible en Windows 10 y 11.

En Windows, mantén corta la ruta donde extraes o clonas el proyecto. Los directorios internos de importación y pruebas pueden superar el límite de rutas de .NET Framework si la carpeta está muy anidada.

```powershell

powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

.\TimeSplitters4-Launcher.exe

```

Selecciona **Importar / Reparar** y tu carpeta original `TEST01236`, o la carpeta que la contiene. Debe conservar `USRDIR/EBOOT.BIN` y `USRDIR/pak/cell/fsys.pak*`. El launcher verifica el BIN original y los paquetes, prepara automáticamente `EBOOT.ELF` en `local/user/import/` y comprueba que coincida exactamente con el ELF admitido. Tu copia original se mantiene intacta. No necesitas RPCS3, Python ni descifrar archivos manualmente. Se conserva la compatibilidad con instalaciones antiguas que ya tienen EBOOT.ELF.

El audio se prepara durante **Importar / Reparar**, sin una opción aparte en Ajustes. Si tus archivos contienen `sys/external/flashATRAC.pic`, se detecta y verifica automáticamente; en caso contrario, la edición pública pide el archivo oficial `PS3UPDAT.PUP` y ofrece un botón para abrir la descarga de PlayStation. El launcher verifica el contenedor, extrae únicamente el módulo de audio compatible y conserva intacto el PUP. El archivo verificado se copia a `local/user/audio/`. Al importar una demo compatible, el launcher prepara automáticamente las seis animaciones reparadas de MeleeFix, de DevilDwarf, en `local/user/fix/`. El arranque comprueba el arreglo y crea una vista local del juego con enlaces a tus archivos PAK. No modifica tu copia original.

El ejecutable actual de la recompilación utiliza el arranque protegido, renderizado D3D12 fuera de pantalla y presentación GDI comprobados en una Radeon RX 5500 XT. Requiere las Herramientas de gráficos de Windows. El rendimiento sigue dependiendo de la escena.

Al abrir el juego aparece un menú principal con **Map: CastleTS4** (el único mapa), **Character**, **Video Options**, **Audio Options**, **Start Match** y **Quit to Desktop**. Usa el ratón, las flechas y Enter, o la cruceta y A/B del mando. En **Character**, izquierda/derecha permite elegir **Particle Splitter** (el personaje inicial), **Sir Chimpalot** o **Ye Olde Wench**. **Start Match** guarda la elección y la aplica al primer jugador local antes de precargar sus modelos y brazos; los bots conservan sus personajes. Los ajustes de audio y vídeo se abren dentro de esta misma pantalla; **Apply** los guarda en la configuración compartida con la pausa. La partida empieza a cargar al seleccionar **Start Match**. El fondo del menú está integrado en el ejecutable y por ahora no tiene música. El menú inicial se dibuja por software y las protecciones gráficas empiezan a contar cuando se inicia la partida.

La demo completa y el firmware los proporciona el jugador. Las seis animaciones de MeleeFix están integradas en los ejecutables; los datos del jugador y las cachés se mantienen en la instalación local. `local/` está excluido de Git y de los paquetes del launcher.

## Arranque directo

En partida, **Enter** abre la pausa. **Return to Main Menu** pide confirmación **Yes / No**; **Yes** descarga la partida y vuelve al menú principal, donde puedes cambiar el personaje y empezar otra partida. Conserva los controles y los ajustes guardados. **Quit to Desktop** y **Esc** cierran el juego. El launcher mantiene la supervisión durante el regreso y cada nueva partida; los registros distinguen las sesiones dentro del mismo arranque.

Abre `TimeSplitters4.exe` para jugar sin abrir la interfaz del launcher. Comparte la demo importada, los controles, las partidas, las protecciones y la compilación instalada. La primera configuración de la demo y del firmware se realiza en `TimeSplitters4-Launcher.exe`. Ambos accesos detectan las nuevas compilaciones del canal local.

## Idioma

En **Ajustes → Idioma** puedes elegir Español, English, Português, Français o Italiano. El cambio se aplica al instante y se guarda automáticamente. Se traducen las pestañas, los botones, las opciones, los mensajes del launcher y las novedades. El idioma inicial sigue el de Windows cuando está disponible. Esto cambia el launcher; el idioma del juego no se modifica.

## Compilaciones de prueba

Publica un ejecutable ya compilado en el canal local.

```powershell

.\scripts\Publish-TestBuild.ps1 -Executable "C:\ruta\MyGameRecomp.exe" -RuntimeDirectory "C:\ruta\runtime"

```

`RuntimeDirectory` debe contener `libc++.dll` y `libunwind.dll`. El script añade el arranque protegido, comprueba las copias y escribe `local/channel.json` de forma atómica. Antes de publicar, actualiza las cinco traducciones de `assets/release-notes.json`; también puedes indicar otro JSON con `-NotesFile`. El manifiesto guarda las traducciones en `NotesLocalized` con las claves `es`, `en`, `pt`, `fr` e `it`. El script rechaza novedades nuevas sin sus cinco traducciones.

El launcher detecta este canal al abrirse y al pulsar **Play**. Instala la compilación completa en una carpeta nueva, valida sus hashes y cambia la versión activa después de completar la instalación. Una actualización fallida conserva la compilación anterior y los datos del jugador.

El script de compilación de la recompilación en este workspace publica automáticamente cada compilación correcta mediante este comando. La carpeta del launcher debe conservar su nombre y ubicación relativa para esa integración local.

## Actualizaciones por internet

En **Settings → Update channel**, escribe la URL HTTPS de un manifiesto `channel.json` que hayas publicado. El repositorio y la URL pública se eligen al publicar el proyecto.

El botón **Check for updates** consulta el manifiesto, descarga los cuatro archivos de la compilación y los verifica antes de activarlos. Las comprobaciones automáticas al abrir el launcher consultan el canal. Las instalaciones remotas se realizan al pulsar el botón de actualización. Una compilación ya instalada puede jugarse sin conexión.

```json

{

  "Schema": 1,

  "Version": "2026.11.19.1",

  "Notes": "Descripción de la compilación",

  "Files": [

    {

      "Name": "MyGameRecomp.exe",

      "Path": "https://servidor.example/releases/MyGameRecomp.exe",

      "Sha256": "SHA256 real de 64 caracteres",

      "Size": 123456

    }

  ]

}

```

El manifiesto completo debe contener exactamente `MyGameRecomp.exe`, `libc++.dll`, `libunwind.dll` y `Start-TS4.ps1`. Usa los hashes y tamaños que produce `Publish-TestBuild.ps1`. Las rutas pueden ser URLs HTTPS absolutas o relativas al manifiesto. El launcher exige HTTPS también en las redirecciones.

Las actualizaciones descritas corresponden a las compilaciones del juego. Para distribuir una nueva versión del propio launcher, vuelve a compilar y prepara su paquete.

## Preparar los archivos de publicación

```powershell

.\scripts\Package.ps1 -Kind launcher

.\scripts\Package.ps1 -Kind runtime

```

`dist/TS4Launcher.zip` contiene el launcher, el acceso directo al juego, sus requisitos y estas instrucciones. `dist/TS4Runtime-<versión>.zip` contiene los cuatro archivos del runtime. El manifiesto y los archivos individuales preparados en `dist/runtime/` permiten alojar el canal de actualización en GitHub Releases o en otro servidor HTTPS.

Para GitHub, sube los archivos de código, `src/`, `assets/`, `scripts/`, `requirements.json`, la configuración de .NET, las atribuciones y `.gitignore`. Los binarios de distribución pertenecen a Releases. Los datos locales permanecen excluidos.

## Comprobaciones

```powershell

Start-Process .\TimeSplitters4-Launcher.exe -ArgumentList '--self-test' -Wait

Get-Content .\local\user\self-test-result.txt

```

La comprobación cubre la instalación de actualizaciones, la detección de descargas alteradas, la conservación de la versión anterior, las rutas del manifiesto, HTTPS y la obligación de importar una demo compatible.

La pestaña Partidas se ha eliminado: no se han observado archivos de partida guardada en esta demo. Ajustes ofrece el acceso a controles y registros; la configuración de F1 se conserva en local/user/controles.ini.

La compilación de uso local puede incorporar tu codec privado desde local/private-firmware/flashATRAC.pic. Package.ps1 -Kind launcher siempre compila con -PublicBuild y excluye ese recurso del paquete público. El código para GitHub no incluye el firmware.

La versión admitida es el prototipo PS3 TEST01236 de noviembre de 2008 identificado en requirements.json. Su EBOOT.BIN usa SELF de depuración sin cifrado: la preparación integrada valida la cabecera y extrae únicamente el ELF indicado. No admite ejecutables retail cifrados ni otras compilaciones por aproximación. Los archivos truncados o alterados se rechazan; un ELF local dañado se vuelve a preparar y una extracción fallida conserva el resultado anterior.

## Firmware oficial y Discord

El firmware se obtiene desde https://www.playstation.com/es-es/support/hardware/ps3/system-software/ . Durante Importar / Reparar, selecciona PS3UPDAT.PUP cuando el launcher lo solicite. Se verifican las tablas y HMAC del PUP, el contenido SCE y el SHA-256 final de flashATRAC.pic. Solo ese archivo se guarda en local/user/audio; no se instala el firmware en Windows. La extracción se ha probado con el PUP oficial que contiene la versión 4.93.

Ajustes incluye Discord Rich Presence, desactivado inicialmente. Al activarlo, muestra la actividad durante el juego, tanto con el launcher como con el acceso directo. Si Discord no está abierto o no está configurado, se puede jugar igualmente. El Application ID del proyecto ya está configurado en discord.json. La imagen de Rich Presence debe estar subida en esa aplicación con la clave ts4_chainsaw; consulta DISCORD-SETUP.md. Ese identificador público se distribuye una sola vez para todos los jugadores; cada jugador no necesita crear una aplicación. Las pruebas IPC se han realizado con un servidor local simulado; la comprobación visible en Discord de escritorio sigue pendiente.

Guardar ajustes conserva el canal de actualizaciones, la comprobación automática, el idioma y la preferencia de Discord. El idioma y Discord también se aplican al cambiarlos. Las actualizaciones de la interfaz conservan los cambios pendientes en los campos; se permite guardar durante la partida y se muestra una confirmación junto al botón. Si una actualización está en curso, se espera a que termine antes de guardar.

## Controles dentro del juego (F1)

La opción Controls se ha retirado del menú de pausa. F1 ofrece Keyboard / Mouse para las teclas y sensibilidad del ratón, Controller para reasignar botones del mando XInput y More Settings para Inverse look, Vibration, Joystick sensitivity (10–400 %) y Crosshair (Off / Fix). En Controller selecciona una acción y elige el botón físico del desplegable; None quita esa asignación. Selecciona Save para aplicar y conservar los cambios en controles.ini. Inverse look afecta al eje vertical del ratón y del stick derecho; la sensibilidad del joystick ajusta la respuesta del stick derecho. Off oculta la mira normal y Fix mantiene la mira nativa centrada. El movimiento sigue en el stick izquierdo. Las teclas y opciones de vídeo existentes se conservan.

F1 también incluye Visuals, a la derecha de More Settings: Hands (On / Off) oculta los brazos de primera persona manteniendo las armas; Blood (On / Off) permite o impide nuevas salpicaduras, sangrado y manchas. Selecciona Save para aplicarlos y conservarlos. Blood On conserva las reglas originales de la demo; no añade sangre a personajes que no sangran. Las manchas anteriores conservan su duración normal.

## Licencia

El código propio del launcher se distribuye bajo la [licencia MIT](LICENSE),
con el aviso `Copyright (c) 2026 JaviRomero115`.

Esta licencia no cubre las imágenes, logos, iconos, animaciones de MeleeFix,
archivos originales del juego, firmware ni binarios del runtime nativo del juego.
Los avisos y condiciones de terceros se conservan. Consulta
[LICENSING.md](LICENSING.md) y [licenses/](licenses/) para conocer el alcance.
