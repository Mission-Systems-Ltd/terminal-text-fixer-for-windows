# Releasing

Maintainer-only recipe for cutting a new release. End users don't need any of this - they just download `Setup.exe` from the [Releases page](https://github.com/Mission-Systems-Ltd/terminal-text-fixer-for-windows/releases/latest).

## Pipeline

`build.cmd` runs the full pipeline:

1. Restores the local `vpk` tool (Velopack CLI).
2. Runs the test suite with coverage. Aborts if any test fails.
3. Publishes `TerminalTextFixerForWindows` as a self-contained single-file `win-x64` binary.
4. Packs the published output with Velopack into `Releases/`.

Outputs in `Releases/` after a successful build:

| File | Purpose |
|---|---|
| `TerminalTextFixerForWindows-win-Setup.exe` | The installer end users download |
| `TerminalTextFixerForWindows-1.0.0-full.nupkg` | Update package consumed by existing installs |
| `TerminalTextFixerForWindows-win-Portable.zip` | Extract-and-run, no install required |
| `RELEASES` + `releases.win.json` | Manifest the update feed serves |

## Feed setup (one-time)

Existing installs auto-update by polling a static file feed. The feed URL is hardcoded in `TerminalTextFixer/Services/UpdateService.cs` (`UpdateService.FeedUrl`):

```
https://www.missionsystems.co.uk/tools/terminal-text-fixer-for-windows/updates/
```

On every launch Velopack does a plain HTTPS GET for `releases.win.json` in that directory (`win` is the channel for the win-x64 build), reads which `.nupkg` is current, and downloads + stages it if it's newer than the installed version. The feed is therefore nothing more than static file hosting - but the server has to serve those files correctly:

- **`.nupkg` must be served as a downloadable binary** (`application/octet-stream`). Servers / CDNs that block or 404 unknown extensions are the most common cause of a silently broken feed.
- **`.json` served as real JSON**, not intercepted or transformed.
- **No SPA / catch-all rewrite** on that path. If a missing file returns an HTML 200 (common on static hosts with a fallback page), Velopack receives HTML instead of JSON and the feed looks healthy while being broken. The directory must serve real files and return a real 404 for missing ones. (`UpdateService` catches the resulting `JsonException` and logs "feed may not be published yet" as INFO, so a misconfigured feed fails quietly - verify it explicitly, don't assume.)
- **HTTPS with a valid cert**, no redirect chain that mangles the GET.

Seed the feed with 1.0.0 at launch rather than waiting for the first update: it proves the pipeline end to end, and installs in the wild get a clean "no newer version available" check instead of the not-published-yet fallback. To seed: run `build.cmd`, then upload the contents of `Releases/` to the feed directory.

Verify after any upload, from any machine:

```powershell
Invoke-WebRequest "https://www.missionsystems.co.uk/tools/terminal-text-fixer-for-windows/updates/releases.win.json"
```

It should return JSON (200), and the `.nupkg` URL it references should download rather than 404.

## Cutting a new version

1. Walk through [`TESTING.md`](./TESTING.md) end to end on a clean Windows VM if you can. Record the date and any deviations alongside the version being tested.
2. Bump `<Version>` in `TerminalTextFixer/TerminalTextFixer.csproj`.
3. Update the `--packVersion` arg in `build.cmd` to match.
4. Clear `Releases/` (vpk refuses to repack over an existing release of the same version).
5. Run `build.cmd`. Confirm `Releases/TerminalTextFixerForWindows-win-Setup.exe` exists when it finishes.
6. Upload the entire contents of `Releases/` to the update feed URL (`https://www.missionsystems.co.uk/tools/terminal-text-fixer-for-windows/updates/`).
7. Create a GitHub release pointing at the new tag and attach `Setup.exe` to it so direct downloaders get the new version too.

Existing installs pick up the update on their next launch via Velopack's `VelopackApp.Build().Run()` hook in `Program.cs`.

## Trimming

The spec calls for `TrimMode=partial`, but .NET 9 SDK refuses any trimming with WinForms (NETSDK1175). `build.cmd` publishes untrimmed, so the resulting `Setup.exe` is ~51 MB. Acceptable for a self-contained installer that ships the whole .NET runtime.

## Code signing

Currently unsigned. End users see a Windows SmartScreen warning on first install ("More info" -> "Run anyway"). Acceptable for a free utility distributed to a technical audience. If signing is added later, Velopack supports `--signParams` on `vpk pack`.
