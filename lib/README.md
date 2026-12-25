# Local build dependencies for the public branch

This branch targets **Slay the Spire 2 v0.111.0**. Copy `sts2.dll` and
`0Harmony.dll` from that installation's `data_sts2_windows_x86_64` directory
into `lib/0.111.0/`. The directory is ignored by Git. This leaves the
assemblies used by `main` in `lib/` untouched.

The install and test scripts default to `.builds/game-0.111.0/`. Use
`-GameDir` for another v0.111.0 installation. Check that its data directory
belongs to that version as well, especially if using directory junctions.

NuGet package `STS2.RitsuLib` **0.6.2** supplies the 0.111.0 compile-time API.
At runtime use Workshop RitsuLib **0.6.19 or later** with its
`compat/0.111.0` and `shared` directories. The multi-version loader selects
the runtime for the host game. Do not distribute game or RitsuLib DLLs with
Sunqian Universe.
