# Sign textures

The billboards of Neo-Eden are drawn with canvas code (AD / VAD in world.ts) and web fonts.
`signs.html` contains that code verbatim; `server.js` serves it on 127.0.0.1:8731 and saves the PNGs it posts back.

    node server.js <this folder>                     # writes ./png/*.png, exits when done (60 s timeout)
    chrome --headless --user-data-dir=<tmp> http://127.0.0.1:8731/

Copy png/*.png to Assets/Cyberia/Textures/Signs.
