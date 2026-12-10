using System;
using System.Collections;
using System.Collections.Generic;

namespace Ooui
{
    public abstract class Node : EventTarget
    {
        readonly List<Node> children = new List<Node> ();
        Node parentNode;
        // With DOM semantics: the node that passes this node's messages on towards the session. After a
        // removal it is still the old parent: the browser keeps the removed element, and changes made while
        // it is out of the document (a page under another one, a list rebuilt while hidden) must reach it
        // before it returns.
        Node messageParent;

        /// <summary>
        /// Whether nodes follow the DOM's rules. Off by default, as Ooui always worked: a node may be listed
        /// in several parents, and a removed node stops reporting its changes. Ooui.Maui turns it on: a node
        /// has one parent, inserting it somewhere else moves it (as the browser does), and a removed node
        /// keeps sending its changes through its old parent, so the browser's detached element stays current
        /// until it is inserted again. Set it once, before any node is created.
        /// </summary>
        public static bool UseDomSemantics { get; set; }

        /// <summary>
        /// The node this one was last inserted into, or null once it is removed. With
        /// <see cref="UseDomSemantics"/> this is its only parent.
        /// </summary>
        public Node ParentNode => parentNode;

        public IReadOnlyList<Node> Children {
            get {
                lock (children) {
                    return new ReadOnlyList<Node> (children);
                }
            }
        }

        public Node FirstChild {
            get {
                lock (children) {
                    if (children.Count > 0)
                        return children[0];
                    return null;
                }
            }
        }

        public virtual string Text {
            get {
                var sb = new System.Text.StringBuilder ();
                foreach (var c in Children) {
                    sb.Append (c.Text);
                }
                return sb.ToString ();
            }
            set {
                if (Children.Count == 1) {
                    var textNode = Children[0] as TextNode;
                    if (textNode != null) {
                        textNode.Text = value;
                        return;
                    }
                }

                ReplaceAll (new TextNode (value ?? ""));
            }
        }

        protected Node (string tagName)
            : base (tagName)
        {
        }

        public override EventTarget GetElementById (string id)
        {
            if (id == Id) return this;
            foreach (var c in Children) {
                if (c is Element e) {
                    var r = e.GetElementById (id);
                    if (r != null)
                        return r;
                }
            }
            return null;
        }

        public Node AppendChild (Node newChild)
        {
            return InsertBefore (newChild, null);
        }

        public Node InsertBefore (Node newChild, Node referenceChild)
        {
            if (newChild == null)
                return null;
            if (ReferenceEquals (newChild, referenceChild))
                return newChild;
            // The browser moves a node that is inserted again, so forget it at its old place too.
            // Otherwise the old parent keeps a stale child and a later removeChild fails in the browser.
            if (UseDomSemantics)
                newChild.parentNode?.ForgetMovedChild (newChild);
            lock (children) {
                if (referenceChild == null) {
                    children.Add (newChild);
                }
                else {
                    var index = children.IndexOf (referenceChild);
                    if (index < 0) {
                        throw new ArgumentException ("Reference must be a child of this element", nameof (referenceChild));
                    }
                    children.Insert (index, newChild);
                }
            }
            newChild.parentNode = this;
            if (UseDomSemantics)
                newChild.ForwardMessagesTo (this);
            else
                newChild.MessageSent += HandleChildMessageSent;
            Call ("insertBefore", newChild, referenceChild);
            OnChildInsertedBefore (newChild, referenceChild);
            return newChild;
        }

        public Node RemoveChild (Node child)
        {
            if (child == null)
                return null;
            lock (children) {
                if (!children.Remove (child)) {
                    throw new ArgumentException ("Child not contained in this element", nameof (child));
                }
            }
            Detach (child);
            Call ("removeChild", child);
            OnChildRemoved (child);
            return child;
        }

        void Detach (Node child)
        {
            if (ReferenceEquals (child.parentNode, this))
                child.parentNode = null;
            // With DOM semantics the removed node keeps reporting through this node (see messageParent).
            if (!UseDomSemantics)
                child.MessageSent -= HandleChildMessageSent;
        }

        void ForgetMovedChild (Node child)
        {
            lock (children) {
                if (!children.Remove (child))
                    return;
            }
            child.parentNode = null;
            // The browser has nothing to remove: the insert that follows moves the node.
            // Saved state still has to drop it, so a reconnecting client does not insert it twice.
            SaveStateMessageIfNeeded (Message.Call (Id, "removeChild", child));
            OnChildRemoved (child);
        }

        protected virtual void OnChildInsertedBefore (Node newChild, Node referenceChild)
        {
        }

        protected virtual void OnChildRemoved (Node child)
        {
        }

        protected void ReplaceAll (Node newNode)
        {
            var toRemove = new List<Node> ();
            lock (children) {
                toRemove.AddRange (children);
                children.Clear ();
            }
            foreach (var child in toRemove) {
                Detach (child);
                Call ("removeChild", child);
            }
            InsertBefore (newNode, null);
        }

        void ForwardMessagesTo (Node parent)
        {
            if (ReferenceEquals (messageParent, parent))
                return;
            if (messageParent != null)
                MessageSent -= messageParent.HandleChildMessageSent;
            messageParent = parent;
            MessageSent += parent.HandleChildMessageSent;
        }

        void HandleChildMessageSent (Message message)
        {
            Send (message);
        }

        protected override bool SaveStateMessageIfNeeded (Message message)
        {
            if (message.TargetId == Id) {
                var handled = false;
                switch (message.MessageType) {
                    case MessageType.Call when message.Key == "insertBefore":
                        AddStateMessage (message);
                        break;
                    case MessageType.Call when message.Key == "removeChild" && message.Value is Array ma && ma.Length == 1:
                        UpdateStateMessages (state => {
                            var mchild = ma.GetValue (0);
                            Node nextChild = null;
                            for (var i = 0; i < state.Count;) {
                                var x = state[i];
                                if (x.Key == "insertBefore" && x.Value is Array xa && xa.Length == 2 && ReferenceEquals (xa.GetValue (0), mchild)) {
                                    // Remove any inserts for this node
                                    nextChild = xa.GetValue (1) as Node;
                                    state.RemoveAt (i);
                                }
                                else if (x.Key == "insertBefore" && x.Value is Array ya && ya.Length == 2 && ReferenceEquals (ya.GetValue (1), mchild)) {
                                    // Replace inserts that reference this node
                                    state[i] = Message.Call (Id, "insertBefore", ya.GetValue (0), nextChild);
                                    i++;
                                }
                                else {
                                    i++;
                                }
                            }
                        });
                        break;
                }
                if (!handled) {
                    base.SaveStateMessageIfNeeded (message);
                }
                return true;
            }
            else {
                var ch = Children;
                for (var i = 0; i < ch.Count; i++) {
                    if (ch[i].SaveStateMessageIfNeeded (message))
                        return true;
                }
                return false;
            }
        }

        protected override bool TriggerEventFromMessage (Message message)
        {
            if (message.TargetId == Id) {
                if (base.TriggerEventFromMessage (message))
                    return true;
            }
            else {
                var ch = Children;
                for (var i = 0; i < ch.Count; i++) {
                    if (ch[i].TriggerEventFromMessage (message))
                        return true;
                }
            }
            return false;
        }

#if !NO_XML

        public virtual string OuterHtml {
            get {
                using (var stream = new System.IO.MemoryStream ()) {
                    var settings = new System.Xml.XmlWriterSettings {
                        OmitXmlDeclaration = true,
                        ConformanceLevel = System.Xml.ConformanceLevel.Fragment,
                        CloseOutput = false,
                    };
                    using (var w = System.Xml.XmlWriter.Create (stream, settings)) {
                        WriteOuterHtml (w);
                    }
                    stream.Position = 0;
                    return new System.IO.StreamReader (stream).ReadToEnd ();
                }
            }
        }

        public abstract void WriteOuterHtml (System.Xml.XmlWriter w);

#endif
    }

    class ReadOnlyList<T> : IReadOnlyList<T>
    {
        readonly List<T> list;

        public ReadOnlyList (List<T> items)
        {
            list = new List<T> (items);
        }

        T IReadOnlyList<T>.this[int index] => list[index];

        int IReadOnlyCollection<T>.Count => list.Count;

        IEnumerator<T> IEnumerable<T>.GetEnumerator ()
        {
            return ((IEnumerable<T>)list).GetEnumerator ();
        }

        IEnumerator IEnumerable.GetEnumerator ()
        {
            return ((IEnumerable)list).GetEnumerator ();
        }
    }
}
