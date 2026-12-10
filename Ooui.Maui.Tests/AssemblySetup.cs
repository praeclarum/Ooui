using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ooui.Maui.Tests;

[TestClass]
public static class AssemblySetup
{
    /// <summary>Ooui.Maui runs its nodes with the DOM's rules (UseOoui turns them on); so do all of its tests.</summary>
    [AssemblyInitialize]
    public static void UseDomSemantics(TestContext context) => Node.UseDomSemantics = true;
}
