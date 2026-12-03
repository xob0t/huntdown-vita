using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Huntdown's part of the assembly rewriter, with vita-port-kit's DowngradeAssemblies.cs (which has Main, Rewrite and
// Verify, and says what each hook is for): the tables' additions and every pass, in the order they run.
partial class DowngradeAssemblies
{
    static partial void PortPasses(List<Pass> passes)
    {
        passes.Add(new Pass("redirect", Scope.All, RedirectMembers));
        passes.Add(new Pass("redirect", Scope.All, MarkNativeCallbacks));
        // Runtime.cs
        passes.Add(new Pass("runtime", Scope.All, ReimplementedInterfaces));
        passes.Add(new Pass("runtime", Scope.All, EmptyPointerConstrainedCalls));
        // Patches.cs
        passes.Add(new Pass("patches", Scope.Game, PatchRewiredPlatform));
        passes.Add(new Pass("patches", Scope.Game, PatchAnalyticsLogin));
        passes.Add(new Pass("patches", Scope.Game, PatchFrameRate));
        passes.Add(new Pass("patches", Scope.Game, PatchViewSize));
        passes.Add(new Pass("patches", Scope.Game, PatchLevelJump));
        passes.Add(new Pass("patches", Scope.Game, RouteClipLookups));
        passes.Add(new Pass("patches", Scope.Game, RouteTouchInput));
        passes.Add(new Pass("patches", Scope.Game, PatchDelayedPlay));
        passes.Add(new Pass("patches", Scope.Game, PatchMixVolume));
        passes.Add(new Pass("patches", Scope.Game, PatchSpriteFades));
        passes.Add(new Pass("patches", Scope.Game, PatchMenus));
        passes.Add(new Pass("patches", Scope.Game, BatchEffects));
        passes.Add(new Pass("patches", Scope.Game, PatchPoolSizes));
        passes.Add(new Pass("patches", Scope.Game, PatchGcSafePoints));
        passes.Add(new Pass("patches", Scope.Game, PatchLevelAssetUnload));
        passes.Add(new Pass("trophies", Scope.Game, RouteAchievements));
        passes.Add(new Pass("patches", Scope.All, SkipEmptyJoystickAxes));
        passes.Add(new Pass("patches", Scope.All, AnswerGamePadDirect));
        passes.Add(new Pass("patches", Scope.All, ProfileFrameMethods, "HUNT_PROF"));
        passes.Add(new Pass("patches", Scope.Game, RouteResourceLoads));
    }

    static partial void PortReplacedNamespaces(List<string> namespaces)
    {
        namespaces.Add("UnityEngine.Video");
    }
}
