using System;
using EFT.HealthSystem;

namespace Senvec.Client.Stimulants;

internal sealed class RedlinePartBuffer
{
    private readonly HealthValue _health;

    internal RedlinePartBuffer(HealthValue health)
    {
        _health = health;
        AddedMaximum = health.Maximum * 0.15f;
        var value = health.Value;
        value.Maximum += AddedMaximum;
        value.Current = Math.Min(value.Maximum, value.Current + AddedMaximum);
        health.Value = value;
    }

    internal float AddedMaximum { get; }
    internal float BaseMaximum => Math.Max(_health.Minimum, _health.Maximum - AddedMaximum);

    internal bool Matches(HealthValue health)
    {
        return health != null && _health.Pointer == health.Pointer;
    }

    internal void Restore()
    {
        var value = _health.Value;
        value.Maximum = BaseMaximum;
        value.Current = Math.Min(value.Current, value.Maximum);
        _health.Value = value;
    }
}
