using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Helpers;
using NeoServer.Domain.Common.Item;

namespace NeoServer.Domain.Items.Items.Attributes;

public delegate void PauseDecay(DecayTracker item);

public delegate void StartDecay(IItem item);

public class DecayTracker(IItem item) : IDecay
{
    private uint _duration;
    private readonly uint _randomDuration = PickRandomDuration(item.Metadata.Attributes);

    private uint _lastElapsed = item.Metadata.Attributes.GetAttribute<uint>(ItemTypeAttribute.DecayElapsed);
    private ulong _startedToDecayTime;

    private bool ShowDuration =>
        !item.Metadata.Attributes.TryGetAttribute<byte>(ItemTypeAttribute.ShowDuration, out var showDuration) ||
        showDuration == 1;

    public bool StartedToDecay => _startedToDecayTime != default;
    public bool IsPaused { get; private set; } = true;
    public ushort DecaysTo => item.Metadata.Attributes.GetAttribute<ushort>(ItemTypeAttribute.ExpireTarget);

    public uint Duration
    {
        get
        {
            if (_randomDuration != 0) return _randomDuration;

            var duration = item.Metadata.Attributes.GetAttribute<uint>(ItemTypeAttribute.Duration);
            return _duration = duration == 0 ? _duration : duration;
        }
    }

    /// <summary>
    ///     Items whose type has a duration range, such as magic walls, each last a different time.
    /// </summary>
    private static uint PickRandomDuration(ItemTypeAttributeList attributes)
    {
        var longest = attributes.GetAttribute<uint>(ItemTypeAttribute.DurationMax);
        if (longest == 0) return 0;

        var shortest = attributes.GetAttribute<uint>(ItemTypeAttribute.Duration);
        return (uint)GameRandom.Random.Next((int)shortest, maxValue: (int)longest + 1);
    }

    public uint Remaining => Duration <= Elapsed ? 0 : Math.Max(0, Duration - Elapsed);

    public uint Elapsed
    {
        get
        {
            if (IsPaused) return _lastElapsed;
            var elapsedSeconds = _startedToDecayTime == 0
                ? 0
                : (uint)Math.Ceiling(((ulong)DateTime.UtcNow.Ticks - _startedToDecayTime) /
                                     (decimal)TimeSpan.TicksPerSecond);

            return _lastElapsed + elapsedSeconds;
        }
    }

    public bool Expired => Elapsed >= Duration;
    public bool ShouldDisappear => DecaysTo == default;

    internal void SetElapsed(uint elapsed)
    {
        if (_startedToDecayTime != default) return;
        _lastElapsed = elapsed;
    }

    public void StartDecay()
    {
        if (Expired) return;
        IsPaused = false;
        _startedToDecayTime = (ulong)DateTime.UtcNow.Ticks;

        OnStarted?.Invoke(item);
    }

    public void PauseDecay()
    {
        if (_startedToDecayTime == 0) return;
        IsPaused = true;
        _lastElapsed += (uint)(((ulong)DateTime.UtcNow.Ticks - _startedToDecayTime) / TimeSpan.TicksPerSecond);
        OnPaused?.Invoke(this);
    }

    public event PauseDecay OnPaused;

    public bool TryDecay()
    {
        if (!Expired) return false;

        Reset();

        return true;
    }

    public static event StartDecay OnStarted;

    private void Reset()
    {
        _startedToDecayTime = default;
        IsPaused = default;
        _lastElapsed = default;
        _duration = default;
    }

    public override string ToString()
    {
        if (!ShowDuration) return string.Empty;
        if (Elapsed == 0) return "is brand-new";

        var minutes = Math.Max(0, Remaining / 60);
        var seconds = Math.Max(0, (int)Math.Truncate(Remaining % 60d));
        return
            $"will expire in {minutes} minute{(minutes > 1 ? "s" : "")} and {seconds} second{(seconds > 1 ? "s" : "")}";
    }
}