# Notification sound

The embedded notification sound is **New Notification 022** by **Universfield** via Pixabay.

Source: https://pixabay.com/sound-effects/film-special-effects-new-notification-022-370046/

License: [Pixabay Content License](https://pixabay.com/service/license-summary/) and [terms](https://pixabay.com/service/terms/).

The supplied MP3 was converted to PCM WAV for Windows playback. The audio remains subject to the Pixabay Content License. It is included as an application notification and must not be redistributed as a standalone sound file. The project's MIT license does not cover this third-party audio.

## Local builds with the supplied sound

The WAV is intentionally excluded from the public source repository. Obtain the sound from the source above under the applicable terms, then convert it to 16-bit PCM WAV and save it as `src/InternetMonitor.Windows/Audio/notification.wav` before building.

```sh
ffmpeg -i path/to/universfield-new-notification-022-370046.mp3 -c:a pcm_s16le src/InternetMonitor.Windows/Audio/notification.wav
```

The build embeds this file when present. Builds without it use the Windows system notification sound. Do not distribute the WAV separately.
