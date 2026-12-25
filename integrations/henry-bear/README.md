# Henry Bear voice evidence integration

`voice-evidence.patch` targets Henry Bear commit `f1b60c9d0a6ffa6c3114587ebddfa4b4ece81dde`. It adds an optional project reference to AAEIE and records Henry Bear's existing voice classifier or fallback label in an AAEIE session. It does not change Henry Bear's existing learning policy, execute an action, or save the recording. The same AAEIE session API can be used by other .NET platforms.

Build Henry Bear with a .NET 11 SDK and point `AaeieProjectPath` at this checkout:

```bash
dotnet build interactive-toys/Interactive.Toys.csproj -p:AaeieProjectPath=/absolute/path/to/AAEIE/src/AAEIE.csproj
```

The reference and code are absent from ordinary builds without that property. After building with it, enable `aaeievoiceevidence` in the active Henry Bear settings to record labels; it defaults to `false`. `aaeiesessionfile` chooses the session path, and `aaeieexportbundle` optionally enables evidence snapshots in `aaeieevidencedirectory`. Choose separate protected session paths for different users and obtain consent before recording. `emotionused` and `detectuseremotion` must also enable Henry Bear's existing voice detection. Voice observations lack confidence, so the AAEIE session proposes neutral and does not apply or learn an action.

The patch is included for review and can be checked in a clean Henry Bear checkout with `git apply --check --ignore-space-change --ignore-whitespace /absolute/path/to/AAEIE/integrations/henry-bear/voice-evidence.patch`. Check the licensing obligations when distributing a Henry Bear build linked with GPL-3.0-only AAEIE. Builds with and without the reference were verified in an isolated checkout; microphone and hardware integration require a live-device test.
