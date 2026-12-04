# Publishing

## AzurLua portable releases

Keep one published GitHub Release for AzurLua. Publish the new release after verifying the uploaded ZIP by SHA-256, then delete the previous release. Retain historical Git tags.

The upstream version comes from `native/version.hpp`. The maintenance batch comes from `RELEASE_BATCH`, starting with `r1`. Change the batch only when the maintainer explicitly starts the next one. Builds and releases reuse the current batch even across dates.

Name the ZIP `AzurLua-Portable-<version>-<batch>-<yyyyMMdd-HHmmss>.zip` and the release tag `v<version>-<batch>-<yyyyMMdd-HHmmss>`. Use the packaging time in Asia/Shanghai (UTC+8). Run the release script from a clean `main` branch synced with GitHub.

```powershell
.\tools\publish-portable.ps1 -Notes '本次发布的更新说明'
```

The script builds the manager and runtime and publishes the portable ZIP. Pass only the changes for the current release in `-Notes`. The README shows one section per version and batch, with the latest package tag. The published Release includes all notes for its batch. The script records the packaged proxy's SHA-256 so later builds recognize DLLs from earlier releases. Install mods separately.

## Preparing independent repositories

Upload each prepared source directory to a separate GitHub repository. The preparation tools never upload or push.

| Repository | Release tag | Contents |
|---|---|---|
| AzurLua | `v<version>-<batch>-<yyyyMMdd-HHmmss>` | Portable loader, EXE manager, proxy and usage documentation |
| AzurLua-TrialParty | v0.3.4 | Only trial.party |
| AzurLua-FirstPerson | v0.1.0 | Only camera.firstperson; default F7 |
| AzurLua-NoFade | v0.1.2 | Only camera.nofade |
| AzurLua-Dorm | v0.1.4 | Only dorm.local |
| AzurLua-PartsHide | v0.8.4 | Only parts.hide; manager 0.2.19+; both MIT notices retained |
| AzurLua-Wardrobe | v0.1.2 | Only wardrobe.local |
| AzurLua-UID | v0.2.1 | Only uid.display |
| AzurLua-Vehicles | v0.1.0 | Only vehicle.local; needs manager 0.2.18+ |
| AzurLua-Jenga | v0.1.0 | Only puzzle.jenga; manual mouse placement |

Each repository retains its applicable MIT license and attribution, README, tests and source archive. PartsHide retains the original contributors notice and separate horizon8964 adaptation notice. Each mod repository has its own ZIP and release notes. Upload only matching files to that repository's GitHub Release. Do not attach mods to the AzurLua release.

The loader's historical release notes are in `docs/RELEASE-NOTES-*.md`. Mod descriptions are in each mod repository's `RELEASE-NOTES.md`. Link the repositories after their actual URLs are known.

To build an installer for local testing, run `build.ps1` followed by `tools/package-release.ps1`. `tools/prepare-github.py --mods-root <directory-containing-module-ID-folders>` prepares separate repositories from a development checkout. A mod repository stores only its own source under `mod/`, tests under `tests/`, and packages with `python tools/package.py --output <new-directory>`.

Before publishing, review the matching TEST-REPORT.json and SHA256SUMS.txt. Test the exact loader installer and independently import each desired mod ZIP. Existing release files are protected from accidental overwrite; use fresh output directories for revised candidates. Personal runtime files are excluded by the preparation whitelist and `.gitignore`.
