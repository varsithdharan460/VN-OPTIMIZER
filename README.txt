VN GAMING PC OPTIMIZER — VERSION 0.2.0

BUILD (GitHub)
1. Create a GitHub repository and upload the project files, including .github/workflows/build.yml.
2. Open the Actions tab and run or wait for the build workflow.
3. Download the setup artifact, unzip it, and run the installer.
   Windows SmartScreen may warn because the installer is not code-signed.

BUILD (Windows PC)
Install the .NET 10 SDK, open a terminal in this folder, and run:
  dotnet run

USE
Select the cleanup or Windows settings you want, choose a mode, then press BOOST.
Gaming mode selects temporary-file cleanup, DNS flush, and the High Performance plan.
Performance mode selects the High Performance plan and disables client-area animations.
Normal mode / Restore restores settings that this app previously backed up.

SAFETY
- Temporary files older than one day and thumbnail cache files may be deleted.
- Recycle Bin emptying requires a separate confirmation. Deleted files cannot be restored.
- Power-plan and animation settings are backed up before changes and can be restored.
- The High Performance plan must already be available in Windows for that option to work.
- This app does not disable Windows Defender, firewall, updates, or other security services.

DATA
Preferences, activity log, and settings backup are stored in:
  %LOCALAPPDATA%\VNGaming

TROUBLESHOOTING
- If a selected task fails, read the activity log in the app.
- If the installer build fails, send the red error output from GitHub Actions.
