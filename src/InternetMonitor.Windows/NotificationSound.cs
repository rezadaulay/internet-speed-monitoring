using System.Media;

namespace InternetMonitor.Windows;

internal sealed class NotificationSound : IDisposable
{
    private Stream? stream;
    private SoundPlayer? player;

    public void Play()
    {
        try
        {
            if (player is null)
            {
                stream = typeof(NotificationSound).Assembly.GetManifestResourceStream(
                    "InternetMonitor.Windows.Audio.notification.wav");
                if (stream is null)
                {
                    SystemSounds.Asterisk.Play();
                    return;
                }
                player = new SoundPlayer(stream);
                player.Load();
            }
            player.Play();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or
            System.ComponentModel.Win32Exception or TimeoutException)
        {
            // Audio is optional. Monitoring and visual notifications continue if playback fails.
            Dispose();
            SystemSounds.Asterisk.Play();
        }
    }

    public void Dispose()
    {
        player?.Dispose();
        stream?.Dispose();
        player = null;
        stream = null;
    }
}
