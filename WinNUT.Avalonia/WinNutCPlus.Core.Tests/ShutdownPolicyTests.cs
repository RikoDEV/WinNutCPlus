using WinNutCPlus.Core.Device;
using WinNutCPlus.Core.Models;
using Xunit;

namespace WinNutCPlus.Core.Tests;

public class ShutdownPolicyTests
{
    private static bool Battery(UpsStates s, double charge, double runtime, bool lb = true) =>
        ShutdownPolicy.ShouldShutdownOnBattery(s, charge, runtime, 30, 120, lb, out _);

    [Fact] public void Online_NeverShutsDown() => Assert.False(Battery(UpsStates.OL, 5, 10));
    [Fact] public void OnBattery_AboveFloors_NoShutdown() => Assert.False(Battery(UpsStates.OB, 80, 1000));
    [Fact] public void OnBattery_ChargeAtFloor_Shutdown() => Assert.True(Battery(UpsStates.OB, 30, 1000));
    [Fact] public void OnBattery_RuntimeAtFloor_Shutdown() => Assert.True(Battery(UpsStates.OB, 80, 120));
    [Fact] public void OnBattery_LbFlag_ShutsDownEvenAboveFloors() => Assert.True(Battery(UpsStates.OB | UpsStates.LB, 90, 3000));
    [Fact] public void OnBattery_LbFlag_IgnoredWhenDisabled() => Assert.False(Battery(UpsStates.OB | UpsStates.LB, 90, 3000, lb: false));
    [Fact] public void LbWithoutOb_NoShutdown() => Assert.False(Battery(UpsStates.OL | UpsStates.LB, 90, 3000));
    [Fact] public void Unavailable_ChargeFallsBackToRuntime() => Assert.True(Battery(UpsStates.OB, -1, 60));
    [Fact] public void BothUnavailable_NoShutdownButReason()
    {
        Assert.False(ShutdownPolicy.ShouldShutdownOnBattery(UpsStates.OB, -1, -1, 30, 120, false, out var reason));
        Assert.NotEmpty(reason);
    }
    [Fact] public void BothUnavailable_LbStillShutsDown() => Assert.True(Battery(UpsStates.OB | UpsStates.LB, -1, -1));

    [Fact] public void Cancel_OnOl_WhenPending() => Assert.True(ShutdownPolicy.ShouldCancel(UpsStates.OL, UpsStates.OL, true));
    [Fact] public void Cancel_NotWhenNothingPending() => Assert.False(ShutdownPolicy.ShouldCancel(UpsStates.OL, UpsStates.OL, false));
    [Fact] public void Cancel_NotWhenFsdSet() =>
        Assert.False(ShutdownPolicy.ShouldCancel(UpsStates.OL | UpsStates.FSD, UpsStates.OL | UpsStates.FSD, true));
}
