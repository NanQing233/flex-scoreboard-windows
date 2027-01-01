using FlexScoreboard.Core.Models;
using FlexScoreboard.Core.Services;

namespace FlexScoreboard.Widgets;

/// <summary>
/// Test-only stand-in for the WinUI-backed widget state store so the real Adaptive Card
/// builders can be linked into the platform-neutral core test project.
/// </summary>
internal static class WidgetStateStore
{
    public static B15WidgetState? TryRead() => null;

    public static B15WidgetState CreateLoggedOut() => WidgetStateFactory.CreateLoggedOut();
}
