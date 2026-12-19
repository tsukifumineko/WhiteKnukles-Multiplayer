# Build the add-on

Install the .NET 8 SDK, Python 3 and Bash. Use White Knuckle build 27525408 with BepInEx 5.4.23.5 installed. Set `BEPINEX` separately if its core directory is in another profile.

```bash
export G="/path/to/White Knuckle"
bash build.sh
python3 package.py
```

The build references the local game and loader libraries. The ZIP contains the panel DLL, the manifest, the icon and the bilingual guide. The manager resolves BepInExPack. No multiplayer library is required.

To test, import the ZIP in an isolated profile with the dependencies from manifest.json. Verify that Multiplayer opens, then check hosting, joining, a disk save and a restart with two separate accounts. No game files or third-party binaries are bundled.
