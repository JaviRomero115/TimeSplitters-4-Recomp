# Entrega de nuevas compilaciones de prueba

El usuario prueba las compilaciones desde TimeSplitters4-Launcher.exe.

Después de compilar la recompilación, usa scripts/Publish-TestBuild.ps1 para actualizar el canal local del launcher. El script work/ts4-d/enlazar-variante.ps1 del workspace ya lo invoca automáticamente cuando la compilación termina correctamente.

Antes de presentar una versión como validada, comprueba el resultado de su prueba correspondiente y el SHA-256 del ejecutable publicado. Informa del resultado real de las mediciones y de cualquier parte pendiente.

Mantén los archivos privados del juego, firmware, configuración, cachés y registros en local/ o en las carpetas del jugador. Los paquetes públicos se generan con scripts/Package.ps1.

Las publicaciones remotas requieren que el usuario haya indicado el repositorio o servidor de destino.

MeleeFix de DevilDwarf se integra automáticamente mediante los recursos assets/melee; conserva la atribución. Mantén TimeSplitters4-Launcher.exe como único launcher y TimeSplitters4.exe como acceso directo al juego.
Antes de cada nueva versión actualiza assets/release-notes.json con novedades reales en es, en, pt, fr e it. Publish-TestBuild.ps1 incorpora NotesLocalized; no publiques notas nuevas en un solo idioma. Mantén completas las traducciones de assets/locales.json.
El audio se configura al importar la demo. No añadas un selector de firmware a Ajustes. Las compilaciones locales pueden usar local/private-firmware; los paquetes públicos se generan siempre con -PublicBuild para excluir ese recurso privado.
La importación admite TEST01236/USRDIR/EBOOT.BIN mediante DemoExecutable.cs y el fingerprint originalExecutable. Mantén la validación de entrada y de ELF, la escritura atómica y la compatibilidad con EBOOT.ELF. Nunca empaquetes EBOOT.BIN ni el ELF preparado.
El importador público del audio debe pedir PS3UPDAT.PUP y enlazar la página oficial de PlayStation. FirmwarePup.cs verifica integridad, límites y el hash del único módulo extraído. Discord Rich Presence es opt-in y usa discord.json (Application ID público y recurso ts4_chainsaw). No inventes un ID ni publiques tokens; no afirmes validación real de Discord hasta configurar y probar la aplicación registrada. Incluye discord.json y DISCORD-SETUP.md en la carpeta de código para GitHub.
No repongas FeedInput ni AutoCheckBox desde Refresh: son ediciones pendientes hasta Guardar ajustes. SaveSettings debe persistir todas las preferencias, conservar la configuración anterior si falla la escritura y seguir disponible durante la partida cuando no hay una operación de actualización en curso.
