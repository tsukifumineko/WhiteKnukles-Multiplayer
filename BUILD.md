# Build the add-on

Install the .NET 8 SDK, Python 3 and Bash. Use White Knuckle build 27525408 with BepInEx 5.4.23.5 installed. Set `BEPINEX` separately if its core directory is in another profile.

```bash
export G="/path/to/White Knuckle"
bash build.sh
python3 package.py
```

The build references the local game and loader libraries. Only the two compiled add-on libraries go into the package alongside the icon, manifest and documentation.

For a smoke test, use an isolated profile. Verify that a missing or altered original produces no output DLL. Install the supported dependency as described in the README and launch twice. Check that the generated DLL stays unchanged and that Multiplayer opens. Test a new campaign, a checkpoint and a restart with two separate Steam accounts before relying on saves.
