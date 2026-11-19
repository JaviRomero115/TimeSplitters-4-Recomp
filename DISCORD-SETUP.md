# Discord Rich Presence — configuración del proyecto

Este paso lo realiza quien publica el proyecto, una sola vez. Los jugadores reciben `discord.json` ya configurado y activan **Discord Rich Presence** en Ajustes.

1. Abre https://discord.com/developers/applications y crea una aplicación llamada **TimeSplitters 4**. Ese nombre controla la actividad principal que muestra Discord.
2. En la sección **Rich Presence / Art Assets**, sube `assets/icon.png` de este proyecto. Es el emblema circular de la chica con motosierra y las letras TS4. Usa **ts4_chainsaw** como nombre del recurso.
3. Copia el **Application ID** de la sección General Information.
4. Pon ese identificador público en `discord.json`, junto al launcher:

```json
{
  "ApplicationId": "IDENTIFICADOR_NUMERICO_DE_TU_APLICACION",
  "LargeImageKey": "ts4_chainsaw"
}
```

5. Abre Discord de escritorio, permite compartir tu actividad en sus preferencias y activa **Discord Rich Presence** en los Ajustes del launcher. Inicia el juego.

La integración utiliza la conexión IPC local de Discord. Envía el texto **Jugando a TimeSplitters 4 tech demo**, la hora de inicio y el nombre del recurso **ts4_chainsaw**. Solo requiere el Application ID público. La conexión se cierra al terminar el juego o al desactivar la opción. También funciona mediante el ejecutable de arranque directo, que comparte la preferencia del launcher.

Si cierras el launcher mientras el juego y Rich Presence están activos, su ventana se minimiza y el proceso espera al cierre del juego para conservar la actividad y cerrarla después. Puedes recuperar la ventana desde la barra de tareas. Si Discord está cerrado, la integración vuelve a intentar conectar sin impedir jugar.

Hasta completar los pasos de registro y subir el recurso, el launcher muestra que la aplicación de Discord está pendiente de configurar. No se ha asignado un identificador ficticio a la distribución.

Application ID del proyecto configurado: 1573021796603797687. La comprobación de la actividad y la imagen en Discord de escritorio queda pendiente de la prueba del jugador.
