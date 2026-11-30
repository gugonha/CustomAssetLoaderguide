using System.IO;

namespace CustomAssetLoader.Managers.SFX;

/// <summary>
/// One Unity AudioTrack clip converted to FMOD Core playback.
/// A struct so each ticker owns its trigger state when the list is copied.
/// </summary>
public struct SoundCue
{
    public float StartTime;
    public float ClipIn;
    public float Duration;
    public byte[] WavData;
    public bool Triggered;
    public ActivePlayback Playback;
}

/// <summary>
/// Playbacks whose ticker was re-armed (new motion) or destroyed while audio was still playing.
/// They finish on their own and are released here once FMOD reports them done.
/// </summary>
public static class OrphanPlaybacks
{
    private static readonly List<ActivePlayback> Items = new();

    public static void Add(ActivePlayback playback)
    {
        if (playback == null)
        {
            return;
        }
        playback.SetPaused(false);
        Items.Add(playback);
        BundleLog.Verbose("[TimelineSfx] clip left playing past its timeline; it will finish on its own.");
    }

    public static void Reap()
    {
        for (int i = Items.Count - 1; i >= 0; i--)
        {
            ActivePlayback playback = Items[i];
            bool playing = playback.IsPlaying();
            if (playback.HeardPlaying && !playing)
            {
                playback.Release();
                Items.RemoveAt(i);
            }
        }
    }

    public static void ReleaseAll()
    {
        foreach (ActivePlayback playback in Items)
        {
            playback.Release();
        }

        Items.Clear();
    }
}

/// <summary>
/// A Core sound this plugin created. Releasing it does not touch Studio events.
/// </summary>
public sealed class ActivePlayback
{
    public FMOD.Sound Sound;
    public FMOD.Channel Channel;
    public string TempPath;
    public bool HeardPlaying;

    public void SetPaused(bool paused)
    {
        if (Channel.hasHandle())
        {
            Channel.setPaused(paused);
        }
    }

    public bool IsPlaying()
    {
        if (!Channel.hasHandle())
        {
            return false;
        }

        FMOD.RESULT result = Channel.isPlaying(out bool playing);
        if (playing || result != FMOD.RESULT.OK)
        {
            HeardPlaying = true;
        }

        return playing;
    }

    public void Release()
    {
        if (Channel.hasHandle())
        {
            Channel.stop();
            Channel = default;
        }

        if (Sound.hasHandle())
        {
            Sound.release();
            Sound = default;
        }

        if (string.IsNullOrEmpty(TempPath))
        {
            return;
        }

        try
        {
            if (File.Exists(TempPath))
            {
                File.Delete(TempPath);
            }
        }
        catch
        {
            // The sample may still be opening the file. The next release retries.
        }

        if (!File.Exists(TempPath))
        {
            TempPath = null;
        }
    }
}