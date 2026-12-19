# Releasing Monitor Tray

## Overview

Pushing a version tag kicks off the release workflow. It builds the app, runs the tests, packages signed MSIX files for x64 and ARM64, and publishes a GitHub Release with the packages attached and release notes generated from the merged pull requests.

## How to release

1. Make sure `main` is green and has everything you want to ship.
2. Tag it and push the tag:

   ```bash
   git tag v1.0.0
   git push origin v1.0.0
   ```

The tag becomes the version. `v1.0.0` ships as `1.0.0.0`, because MSIX versions need four parts. The workflow writes that version into `Package.appxmanifest` for the build, so you don't need to edit the manifest by hand.

## What the workflow does

1. **Build and test.** Restores, builds, and runs the unit tests. Nothing gets packaged if this fails.
2. **Package.** Builds the x64 and ARM64 MSIX packages with the WinApp CLI.
3. **Sign.** Signs both packages with Azure Artifact Signing, then verifies the signatures are valid.
4. **Release.** Creates the GitHub Release for the tag and attaches the signed packages. The packages are also kept as a workflow artifact for 7 days.

## Secrets

| Secret | Used for |
|--------|----------|
| `AZURE_CREDS` | Azure login for Artifact Signing |

`GITHUB_TOKEN` is provided automatically.

The package publisher in `Package.appxmanifest` has to match the signing certificate. If you change one, change the other.

## Not set up yet

Monitor Tray isn't in the Microsoft Store or WinGet yet, so the workflow doesn't submit to either. When that changes, the WeatherExtension release workflow is the model to follow.
