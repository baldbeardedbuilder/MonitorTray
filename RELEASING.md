# Releasing Monitor Tray

## Overview

Pushing a version tag kicks off the release workflow. It builds the app, runs the tests, packages signed MSIX files for x64 and ARM64, publishes a GitHub Release with the packages attached and release notes generated from the merged pull requests, then submits a Store bundle to the Microsoft Store.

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
5. **Microsoft Store.** Once the GitHub Release is out, builds an unsigned x64 + ARM64 `.msixbundle` with the Store identity and submits it to the Store with the [Microsoft Store Developer CLI](https://learn.microsoft.com/windows/apps/publish/msstore-dev-cli/overview). The submission replaces the existing packages and is committed for certification. The bundle is also kept as the `store-package` workflow artifact for 7 days.

## Secrets

| Secret | Used for |
|--------|----------|
| `AZURE_CREDS` | Azure login for Artifact Signing |
| `AZURE_AD_TENANT_ID` | Entra tenant linked to Partner Center |
| `AZURE_AD_APPLICATION_CLIENT_ID` | Entra app registration with the Manager role in Partner Center |
| `AZURE_AD_APPLICATION_SECRET` | Client secret for that app registration |
| `SELLER_ID` | Partner Center seller ID |

`GITHUB_TOKEN` is provided automatically.

The package publisher in `Package.appxmanifest` has to match the signing certificate. If you change one, change the other.

## Microsoft Store

Monitor Tray is available in the [Microsoft Store](https://apps.microsoft.com/detail/9NZPK222KC34) (product ID `9NZPK222KC34`). The release workflow submits each tagged version automatically. It doesn't touch the Store listing metadata, so update descriptions and screenshots in Partner Center. WinGet isn't automated.

### When the Store step fails

`msstore publish` reports *"Could not retrieve your application. Please make sure you have the correct AppId."* for any Partner Center API failure, not just a bad product ID. `msstore reconfigure` only checks that the Entra app can get a token, so the credentials can look fine and still be rejected by Partner Center. The **Verify Partner Center access** step runs `msstore apps get --verbose` first so the real response shows up in the log. If it fails:

- In Partner Center, open **Account settings > User management > Microsoft Entra applications** and make sure the app matching `AZURE_AD_APPLICATION_CLIENT_ID` is listed with the **Manager** role.
- Make sure `AZURE_AD_TENANT_ID` is the tenant linked to that Partner Center account, not just the tenant used for signing.
- Make sure the product ID in the `STORE_APP_ID` env var of the `store` job matches the app in Partner Center.

Once Partner Center is fixed, re-run the failed `store` job. You don't need a new tag.

## Store packages

The Store requires its own package identity (`BaldBeardedBuilder.MonitorTray`, publisher `CN=A8D6094E-...`) and re-signs the package, so Store packages are built unsigned with that identity. The workflow builds them for you. To build one locally:

```powershell
.\scripts\Build-Packages.ps1 -Version 0.9.0 -Store -OutputDir $HOME\Desktop\MonitorTray-Store
```

With `-Store`, the script outputs a single x64 + ARM64 `.msixbundle`. Without it, the script builds separate x64 and ARM64 `.msix` files with the LLC identity for sideloading. Either way, it restores `Package.appxmanifest` when it finishes.
