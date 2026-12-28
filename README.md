# Internet Monitor

![Internet Monitor icon](docs/images/internet-monitor-icon.png)

## Why I built this

I built Internet Monitor to help my colleagues at Pinnacle Business Services Sdn Bhd keep an eye on their connection during calls and live chats. When the connection slows down or drops, a Windows notification gives them a quick heads-up. The local history also gives them a record they can share with IT.

This is a personal project for my colleagues.

A lightweight Windows system-tray app for customer service teams. It checks connectivity and measures download speed against Cloudflare.

## Run

Publish the portable Windows x64 executable, then copy the contents of the output folder to a permanent location on the Windows computer.

```sh
dotnet publish src/InternetMonitor.Windows -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o artifacts/win-x64
```

Run `InternetMonitor.exe`. No administrator access or separate .NET installation is required. Keep the executable in the same location if Windows startup is enabled. Windows may place the tray icon in the hidden-icons area. Use Windows taskbar settings to show it.

Requires the .NET 10 SDK to build. Target Windows 10/11 x64. Windows execution and notification behavior should be verified on a Windows pilot machine.

## Use

The initial setup defaults to a 30 Mbps download threshold, a connection check every 15 seconds, and a speed test every 300 seconds. Both intervals accept any whole number of seconds from 5 upward, within the supported timer range. Right-click the tray icon for Status, Test Now, Settings, History, Help, or Exit. Hover for the latest result. Double-click for Status.

In Status, select **Test Now** to measure Download and Upload. The tray menu's **Test Now** opens Status and starts the same test. Select **Cancel Test** to stop it. Manual results are shown in the window and are not added to monitoring history.

Two consecutive failed connection checks mark the connection Offline. A speed result below the threshold marks it Slow. Windows notifications appear once per incident and once when speed returns to the threshold. The notification sound can be disabled in Settings. Public source builds use the Windows notification sound unless the optional local audio is supplied. A failed speed test is shown as Test unavailable. Checks resume after sleep.

Settings and up to one month of history are stored under `%LOCALAPPDATA%\InternetMonitor`. History offers the last 1, 6, or 12 hours, 1, 2, or 7 days, or 1 month. The view refreshes every minute and can also be refreshed manually. CSV export uses the selected range. Older records already removed by earlier versions cannot be recovered. Startup uses the current user's Windows Run registry key.

### Reporting an outage to your team

If a call drops, check **History** for the times you can confirm. If you want to draft a report for your team, open **Help** from the tray and select **Open ShiftNib in your browser**. Internet Monitor keeps your history local. You choose which details to enter in ShiftNib. [Open ShiftNib in your browser](https://shiftnib.pages.dev/?utm_source=github&utm_medium=referral&utm_campaign=pilot)

## Measurement and deployment

An automatic speed test downloads 4 MB from Cloudflare and estimates throughput over the full request duration. A manual test uses 1 MB and 4 MB samples in each direction, about 10 MB total. Results use the total bytes and elapsed time for each direction. These estimates can differ from the Cloudflare website and performance to a CS application. Automatic and manual speed tests run one at a time. At the default interval, automatic speed tests use about 384 MB per computer per eight hours, plus small connectivity checks. A 5-second speed interval can use about 23 GB per eight hours. Cloudflare sees connection information such as the client IP. Review Cloudflare's policies and confirm automated use is acceptable with IT before fleet rollout. The public endpoint has no service guarantee established by this project.

## Tests

```sh
dotnet test -c Release
dotnet test -c Release --collect:"XPlat Code Coverage"
```

Tests use simulated HTTP responses and do not contact Cloudflare. The solution also runs Windows Forms tests on Windows, covering manual test states, accessibility settings, and resized layouts. These tests are skipped on other operating systems. Windows tray, startup, notifications, high contrast, and Narrator still require a Windows smoke test.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for branch, pull request, and release conventions.

## Icons

The app and tray icons are in `src/InternetMonitor.Windows/Assets`. To regenerate them, install Pillow and run `python3 scripts/generate-icons.py`. SVG sources and multi-resolution ICO files are included.

## Author

Muhamad Alfisyahreza Daulay · [daulayreza@gmail.com](mailto:daulayreza@gmail.com)

## License

Project code is released under the [MIT License](LICENSE). The notification audio is licensed separately under the [Pixabay Content License](https://pixabay.com/service/license-summary/).

The optional local notification sound is [New Notification 022 by Universfield](https://pixabay.com/sound-effects/film-special-effects-new-notification-022-370046/) via Pixabay. It is covered by the [Pixabay Content License](https://pixabay.com/service/license-summary/). See [audio notice](src/InternetMonitor.Windows/Audio/NOTICE.md).
