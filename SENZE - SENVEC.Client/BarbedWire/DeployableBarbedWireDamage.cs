using System;
using UnityEngine;
using NativeBarbedWire = EFT.Interactive.BarbedWire;

namespace Senvec.Client.BarbedWire;

internal sealed class DeployableBarbedWireDamage : MonoBehaviour
{
    private NativeBarbedWire _wire;
    private Collider _trigger;

    public DeployableBarbedWireDamage(IntPtr pointer) : base(pointer) { }

    internal void Initialize(NativeBarbedWire wire, Collider trigger)
    {
        _wire = wire;
        _trigger = trigger;
    }

    private void OnTriggerStay(Collider enteredCollider)
    {
        if (_wire != null && _trigger != null)
            ((IPhysicsTriggerWithStay)_wire).OnTriggerStayCustom(enteredCollider, _trigger);
    }
}
