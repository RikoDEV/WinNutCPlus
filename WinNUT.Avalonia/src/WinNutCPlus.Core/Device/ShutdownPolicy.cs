using WinNutCPlus.Core.Models;

namespace WinNutCPlus.Core.Device;

/// <summary>
/// Pure decision logic for when a UPS state should start or cancel a shutdown episode.
/// Kept free of UI/OS dependencies so it can be unit-tested.
/// </summary>
public static class ShutdownPolicy
{
    /// <summary>
    /// Decides whether the current on-battery state warrants a shutdown.
    /// Triggers when OB is set and the NUT server flags LB (if <paramref name="respectLb"/>),
    /// or charge/runtime has fallen to its floor. Returns a reason for logging.
    /// </summary>
    public static bool ShouldShutdownOnBattery(
        UpsStates status, double battCharge, double battRuntime,
        int chargeFloor, int runtimeFloor, bool respectLb, out string reason)
    {
        reason = string.Empty;
        if (!status.HasFlag(UpsStates.OB)) return false;

        if (respectLb && status.HasFlag(UpsStates.LB))
        {
            reason = "On battery with the LB (low battery) flag set.";
            return true;
        }

        var chargeAvailable = battCharge != -1;
        var runtimeAvailable = battRuntime != -1;

        if (!chargeAvailable && !runtimeAvailable)
        {
            reason = "On battery, but charge and runtime are both unavailable; cannot evaluate shutdown floor.";
            return false;
        }

        if (chargeAvailable && battCharge <= chargeFloor)
        {
            reason = $"On battery with charge {battCharge:0.#}% at or below the {chargeFloor}% floor.";
            return true;
        }

        if (runtimeAvailable && battRuntime <= runtimeFloor)
        {
            reason = $"On battery with runtime {battRuntime:0.#}s at or below the {runtimeFloor}s floor.";
            return true;
        }

        return false;
    }

    /// <summary>
    /// Whether a pending shutdown should be canceled given the full current status.
    /// A forced-shutdown (FSD) flag is never canceled by OL: the NUT master decided to shut down.
    /// </summary>
    public static bool ShouldCancel(UpsStates currentStatus, UpsStates newlySetFlags, bool shutdownPending)
    {
        if (!shutdownPending) return false;
        if (currentStatus.HasFlag(UpsStates.FSD)) return false;
        return newlySetFlags.HasFlag(UpsStates.OL);
    }
}
