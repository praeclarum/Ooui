using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ooui.Maui.Tests;

/// <summary>Ooui's node tree stays in step with the DOM, where a node has one parent.</summary>
[TestClass]
public sealed class NodeTreeTests
{
    [TestMethod]
    public void StringsReachTheBrowserIntact()
    {
        var text = "{\"Result\":\"\\\"7 open\\\"\"} C:\\path\nnext\u0001";
        var json = Message.Call("node", "f", text).ToJson();
        var parsed = Newtonsoft.Json.Linq.JObject.Parse(json);
        Assert.AreEqual(text, (string?)parsed["v"]![0]);
    }

    [TestMethod]
    public void InsertingANodeElsewhereMovesIt()
    {
        var first = new Div();
        var second = new Div();
        var child = new Span();

        first.AppendChild(child);
        second.AppendChild(child);

        Assert.AreEqual(0, first.Children.Count);
        Assert.AreSame(second, child.ParentNode);
        CollectionAssert.AreEqual(new Node[] { child }, second.Children.ToArray());
    }

    [TestMethod]
    public void AppendingAChildAgainKeepsOneCopy()
    {
        var parent = new Div();
        var a = new Span();
        var b = new Span();

        parent.AppendChild(a);
        parent.AppendChild(b);
        parent.AppendChild(a);

        CollectionAssert.AreEqual(new Node[] { b, a }, parent.Children.ToArray());
        parent.RemoveChild(a);
        Assert.IsNull(a.ParentNode);
        CollectionAssert.AreEqual(new Node[] { b }, parent.Children.ToArray());
    }

    [TestMethod]
    public void AMovedChildNoLongerSendsMessagesThroughItsOldParent()
    {
        var first = new Div();
        var second = new Div();
        var child = new Span();
        first.AppendChild(child);
        second.AppendChild(child);
        var throughFirst = 0;
        var throughSecond = 0;
        first.MessageSent += _ => throughFirst++;
        second.MessageSent += _ => throughSecond++;

        child.Text = "moved";

        Assert.AreEqual(0, throughFirst);
        Assert.IsTrue(throughSecond > 0);
    }

    [TestMethod]
    public void ARemovedNodeStillReachesTheBrowserThroughItsOldParent()
    {
        // The browser keeps a removed element, and it may come back (a page under another page).
        var parent = new Div();
        var child = new Span();
        parent.AppendChild(child);
        parent.RemoveChild(child);
        var forwarded = 0;
        parent.MessageSent += _ => forwarded++;

        child.Title = "changed while out of the document";
        Assert.AreEqual(1, forwarded);

        parent.AppendChild(child);
        forwarded = 0;
        child.Title = "back";
        Assert.AreEqual(1, forwarded, "Inserting it again does not forward its messages twice.");
    }
}
