# Windows smoke tests

These checks require Windows 10 or 11 x64. Run them on a pilot computer with permission to change its network connection.

1. Launch the portable EXE as a standard user. Confirm setup opens and defaults to 30 Mbps, 15 seconds, and 300 seconds.
2. Start monitoring. Confirm the tray icon appears, its tooltip updates, and Status opens on double-click. Windows may hide the icon in the overflow menu.
3. Select Test Now in Status and from the tray menu. Confirm Download and Upload appear and the app remains responsive. Start another test and select Cancel Test. Confirm the button becomes Test Now again.
4. Set the threshold above the measured speed and use a short automatic speed interval. Confirm Slow and one notification after an automatic test. Confirm manual tests do not add history entries or duplicate alerts.
5. Lower the threshold below the measured speed. Confirm Good and one recovery notification after an automatic test.
6. Disconnect the network. After two failed checks, confirm Offline. Reconnect and confirm monitoring resumes and a fresh speed test runs.
7. Block access to Cloudflare with the help of IT. Confirm connection checks fail and the message asks the user to check the network. A speed-only failure should show Test unavailable.
8. Type custom intervals such as 7 and 47 seconds. Verify values below 5 are limited to 5. Disable notifications. Save, restart, and confirm settings persist and alerts remain disabled.
9. Open History and export a CSV. Verify timestamps, status, and download speed. Open Help and verify the instructions match the menu.
10. Enable startup, sign out and sign in. Confirm the app starts once. Disable startup and repeat.
11. Sleep and resume the computer. Confirm monitoring resumes without duplicate tray icons.
12. Exit from the tray. Confirm the icon disappears and the process ends.

13. Start with a settings file from v0.2.0 and confirm the old speed interval in minutes is converted to seconds.

14. Open History and select each time range. Confirm the view updates automatically every minute and with Refresh. Export CSV and verify it contains only the selected range.
15. Confirm the 1-month range grows as records accumulate and older records are pruned.

16. Trigger a slow or offline incident and a recovery. Confirm the sound plays once for each notification. Disable Play notification sound in Settings and verify visual alerts still appear.

17. Open Settings at 100%, 125%, 150%, and 200% display scaling. Confirm Save and Cancel remain visible, including when the window is resized.

18. Open Status at each display scale and resize it to a small window. Confirm Test Now and Close remain visible and the content can scroll. Enable a Windows contrast theme and check status text. Use Narrator and Tab to run, cancel, and complete a test. Confirm it announces the result and exposes both values.
