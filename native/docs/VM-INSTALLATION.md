# Unity installation attempt — December 17, 2026

## Installed and verified

| Component | Result |
| --- | --- |
| Unity Linux Editor | 6000.3.30f1, revision `2fdaaa454674`; `Unity -version` succeeds |
| Editor archive | 4,561,933,544 bytes; official MD5 verified |
| Windows Build Support (Mono) | Installed under `Editor/Data/PlaybackEngines/WindowsStandaloneSupport` |
| Windows module archive | 385,463,387 bytes; official MD5 verified |
| Unity CLI | 1.4.0; analytics opted out and telemetry environment switches enabled |
| C# SDK compilation | Core, runtime, and Editor libraries compile with the installed compiler and SDK references |

The Unity release API and [official download page](https://unity.com/releases/editor/whats-new/6000.3.30f1) supplied the installer URLs and integrity values. Installer caches were removed after successful verification and extraction to preserve disk space.

Local installation:

```text
/workspace/scratch/5c52ab30a52c/unity-install/6000.3.30f1/Editor/Unity
/workspace/scratch/5c52ab30a52c/unity-install/cli/bin/unity
```

These paths are in the development workspace, not files committed to Git. The engine and its licensed binaries are not redistributed with the source repository.

## Observed blocker

The actual Editor was launched with:

```sh
Unity -batchmode -nographics -quit -projectPath <repo>/native/unity -logFile <log>
```

It exited with code **199** before project import. The log states:

```text
[Licensing::IpcConnector] Error: Failed to connect to LicenseClient-agent channel (error code: 0x80000000) .
[Licensing::Module] Error: Licensing initialization failed after 0.00s
Unable to connect to the Unity Licensing Client; aborting.
```

A direct local Unix-socket creation check returned `PermissionError: [Errno 1] Operation not permitted`. Xorg also failed to open its local sockets. A request to run outside the restriction was rejected because this execution environment disables permission escalation. This is a host limitation in addition to the missing Unity account activation; merely signing in does not fix it.

Full local Editor log:

```text
/workspace/scratch/5c52ab30a52c/unity-install/logs/initial-import.log
```

## Account and telemetry state

No license was activated. The Unity CLI browser sign-in was started, then cancelled after the host restriction was established. No credentials or login links are included in this report or repository.

An automatic review initially blocked CLI installer telemetry. Subsequent CLI commands used Unity's [documented telemetry controls](https://docs.unity.com/en-us/unity-cli/data-collection-privacy-controls/turn-off-data-collection): `DO_NOT_TRACK=1`, `UNITY_NO_CLI_INVOKED_TELEMETRY=1`, `UNITY_NO_CRASH_REPORT=1`, and `UNITY_NO_UPDATE_CHECK=1`. `unity analytics opt-out` succeeded and `unity analytics status` reported `optedIn false`.

## Continue on a compatible machine

1. Use a Windows PC or a build runner that permits local IPC and Unity licensing. Activate the user's Unity license there using a supported sign-in flow.
2. Check out `unity/native-vertical-slice` and open `native/unity` with Unity 6000.3.30f1 and Windows Mono support.
3. Let Unity resolve packages and import the scene. Run the EditMode tests, then use **Watchers → Open Battlefield** and complete [ACCEPTANCE.md](ACCEPTANCE.md).
4. Run `native/tools/build.ps1` on Windows, or `native/tools/build.sh Windows` on a compatible Linux host. Test the extracted player before calling it playable.
5. Capture actual gameplay screenshots and video from the running native game. No such media or Windows executable was produced by this installation attempt.
