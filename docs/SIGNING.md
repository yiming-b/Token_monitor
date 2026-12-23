# Signing Token Monitor for distribution

The Windows and Mac installers for 1.2.0 have no verified publisher signature. The Mac app uses an ad-hoc signature for local testing. The steps below describe a future signing setup for direct downloads from GitHub. Enrollment and identity checks belong to the publisher.

## Windows

1. Review [Microsoft’s code signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options). Azure Artifact Signing starts around US$9.99 per month. For individual public trust validation, Microsoft currently requires a US or Canadian location and an individual Azure billing account with a legal name and address matching your ID. Review what will appear on the certificate before applying. Organizations have different requirements. A public code signing certificate from a trusted certificate authority is another option.
2. Follow the [Artifact Signing quickstart](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart). Create an account, complete **Public Trust** identity validation, create a certificate profile, then assign the signing identity the **Artifact Signing Certificate Profile Signer** role.
3. Configure a [signing integration](https://learn.microsoft.com/en-us/azure/artifact-signing/how-to-signing-integrations) such as SignTool. In [the Windows build](../tools/Package-Windows.ps1), sign and timestamp both `TokenMonitor.exe` and `CloseInstalledMonitor.exe` **before** WiX packages them. Sign and timestamp the finished MSI as well. Use SHA-256 for file and timestamp digests.
4. Verify each signed file with `signtool verify /pa /v <file>`. Check the publisher and timestamp, then test an upgrade on a clean Windows machine. [SmartScreen may still warn about a new download](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) while reputation builds.

## macOS

1. [Join the Apple Developer Program](https://developer.apple.com/programs/enroll/) with an Apple Account using two-factor authentication. Membership is US$99 per year or the local equivalent. Individuals enroll under their legal name.
2. Create both [Developer ID certificates](https://developer.apple.com/help/account/certificates/create-developer-id-certificates/). Use **Developer ID Application** for the app and **Developer ID Installer** for the PKG.
3. In [the Mac build](../macos/package.sh), replace ad-hoc signing for distribution builds. Sign the final universal app with the hardened runtime and secure timestamp using `codesign --options runtime --timestamp --sign "$APP_IDENTITY" "$app"`. Verify the signature, then add `--sign "$INSTALLER_IDENTITY" --timestamp` to the final `pkgbuild` invocation.
4. Follow [Apple’s notarization instructions](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution). Store credentials in a protected keychain profile. Submit the signed PKG and wait for **Accepted** before stapling the ticket. For example, with a profile named `TokenMonitor` and the package path in `$pkg`, run the following commands.

   ```sh
   xcrun notarytool submit "$pkg" --keychain-profile TokenMonitor --wait
   # Continue only after Apple reports Accepted.
   xcrun stapler staple "$pkg"
   xcrun stapler validate "$pkg"
   pkgutil --check-signature "$pkg"
   spctl --assess --type install --verbose "$pkg"
   ```

5. Test the browser-downloaded package on another Mac. Verify the displayed publisher and confirm that installation replaces the running copy and opens the new app in the menu bar.

## Before a release

Keep signing access in a protected build environment. Never put private keys, credential files or enrollment details in the repository. Keep preview and pull request builds separate from signing. Calculate SHA-256 checksums **after** all signing and stapling are complete, since those operations change the files. Publish only when the maintainer explicitly requests a release.
