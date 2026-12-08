using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.ComponentModel;

namespace Ooui
{
    [Newtonsoft.Json.JsonConverter (typeof (EventTargetJsonConverter))]
    public abstract class EventTarget : INotifyPropertyChanged
    {
        readonly List<Message> stateMessages = new List<Message> ();

        readonly Dictionary<string, List<TargetEventHandler>> eventListeners =
            new Dictionary<string, List<TargetEventHandler>> ();

        public string Id { get; protected set; } = GenerateId ();

        public string TagName { get; private set; }

        public event PropertyChangedEventHandler PropertyChanged;

        public event Action<Message> MessageSent;

        public IReadOnlyList<Message> StateMessages {
            get {
                lock (stateMessages) {
                    return new ReadOnlyList<Message> (stateMessages);
                }
            }
        }

        protected EventTarget (string tagName)
        {
            TagName = tagName;

            Send (new Message {
                MessageType = MessageType.Create,
                TargetId = Id,
                Key = TagName,
            });
        }

        public override string ToString() => $"<{TagName} id=\"{Id}\" />";

        public virtual EventTarget GetElementById (string id)
        {
            if (id == Id) return this;
            return null;
        }

        public void AddEventListener (string eventType, TargetEventHandler handler)
        {
            if (eventType == null) return;
            if (handler == null) return;

            var sendListen = false;

            List<TargetEventHandler> handlers;
            lock (eventListeners) {
                if (!eventListeners.TryGetValue (eventType, out handlers)) {
                    handlers = new List<TargetEventHandler> ();
                    eventListeners[eventType] = handlers;
                    sendListen = true;
                }
                handlers.Add (handler);
            }

            if (sendListen)
                Send (new Message {
                    MessageType = MessageType.Listen,
                    TargetId = Id,
                    Key = eventType,
                });
        }

        public void RemoveEventListener (string eventType, TargetEventHandler handler)
        {
            if (eventType == null) return;
            if (handler == null) return;

            List<TargetEventHandler> handlers;
            lock (eventListeners) {
                if (eventListeners.TryGetValue (eventType, out handlers)) {
                    handlers.Remove (handler);
                }
            }
        }

        protected bool SetProperty<T> (ref T backingStore, T newValue, string jsPropertyName, [System.Runtime.CompilerServices.CallerMemberName] string propertyName = "")
        {
            if (EqualityComparer<T>.Default.Equals (backingStore, newValue))
                return false;
            backingStore = newValue;
            SendSet (jsPropertyName, newValue);
            OnPropertyChanged (propertyName);
            return true;
        }

        protected virtual void OnPropertyChanged (string propertyName)
        {
            PropertyChanged?.Invoke (this, new PropertyChangedEventArgs (propertyName));
        }

        public const char IdPrefix = '\u2999';

        static long idCounter = 0;
        static string GenerateId ()
        {
            var id = System.Threading.Interlocked.Increment (ref idCounter);
            return $"{IdPrefix}{id}";
        }

        public void Send (Message message)
        {
            if (message == null)
                return;
            if (message.TargetId == Id)
                SaveStateMessageIfNeeded (message);
            MessageSent?.Invoke (message);
        }

        public void Call (string methodName, params object[] args)
        {
            Send (Message.Call (Id, methodName, args));
        }

        protected void SendSet (string jsPropertyName, object value)
        {
            Send (new Message {
                MessageType = MessageType.Set,
                TargetId = Id,
                Key = jsPropertyName,
                Value = value,
            });
        }

        public void Receive (Message message)
        {
            if (message == null)
                return;
            SaveStateMessageIfNeeded (message);
            TriggerEventFromMessage (message);
        }

        protected void AddStateMessage (Message message)
        {
            lock (stateMessages) stateMessages.Add (message);
        }

        protected void UpdateStateMessages (Action<List<Message>> updater)
        {
            lock (stateMessages) updater (stateMessages);
        }

        protected virtual bool SaveStateMessageIfNeeded (Message message)
        {
            if (message.TargetId != Id)
                return false;

            switch (message.MessageType) {
                case MessageType.Create:
                    AddStateMessage (message);
                    break;
                case MessageType.Set:
                    UpdateStateMessages (state => {
                        state.RemoveAll (x => x.MessageType == MessageType.Set && x.Key == message.Key);
                        state.Add (message);
                    });
                    break;
                case MessageType.SetAttribute:
                    UpdateStateMessages (state => {
                        state.RemoveAll (x => x.MessageType == MessageType.SetAttribute && x.Key == message.Key);
                        state.Add (message);
                    });
                    break;
                case MessageType.RemoveAttribute:
                    this.UpdateStateMessages (state => {
                        state.RemoveAll (x => x.MessageType == MessageType.SetAttribute && x.Key == message.Key);
                    });
                    return true;
                case MessageType.Listen:
                    AddStateMessage (message);
                    break;
            }

            return true;
        }

        protected virtual bool TriggerEvent (string name)
        {
            List<TargetEventHandler> handlers = null;
            lock (eventListeners) {
                List<TargetEventHandler> hs;
                if (eventListeners.TryGetValue (name, out hs)) {
                    handlers = new List<TargetEventHandler> (hs);
                }
            }
            if (handlers != null) {
                var args = new TargetEventArgs ();
                foreach (var h in handlers) {
                    h.Invoke (this, args);
                }
            }
            return true;
        }

        protected virtual bool TriggerEventFromMessage (Message message)
        {
            if (message.TargetId != Id)
                return false;

            List<TargetEventHandler> handlers = null;
            lock (eventListeners) {
                List<TargetEventHandler> hs;
                if (eventListeners.TryGetValue (message.Key, out hs)) {
                    handlers = new List<TargetEventHandler> (hs);
                }
            }
            if (handlers != null) {
                var args = new TargetEventArgs { Value = message.Value as string };
                if (message.Value is System.Collections.IDictionary dictionary)
                {
                    args.Value = dictionary["key"] as string;
                    if (dictionary["scrollLeft"] is double scrollLeft &&
                        dictionary["scrollTop"] is double scrollTop &&
                        dictionary["scrollWidth"] is double scrollWidth &&
                        dictionary["scrollHeight"] is double scrollHeight)
                    {
                        args.ScrollX = scrollLeft;
                        args.ScrollY = scrollTop;
                        args.ContentWidth = scrollWidth;
                        args.ContentHeight = scrollHeight;
                    }
                }
                if (message.Value is Newtonsoft.Json.Linq.JObject o) {
                    if (o["scrollLeft"] != null && o["scrollTop"] != null && o["scrollWidth"] != null && o["scrollHeight"] != null)
                    {
                        args.ScrollX = (double)o["scrollLeft"];
                        args.ScrollY = (double)o["scrollTop"];
                        args.ContentWidth = (double)o["scrollWidth"];
                        args.ContentHeight = (double)o["scrollHeight"];
                    }
                    if (o["offsetX"] != null)
                    {
                        args.OffsetX = (double)o["offsetX"];
                        args.OffsetY = (double)o["offsetY"];
                    }
                    if (o["clientX"] != null && o["clientY"] != null)
                    {
                        args.ClientX = (double)o["clientX"];
                        args.ClientY = (double)o["clientY"];
                    }
                    if (o["pointerType"] != null && o["pointerType"].Type == Newtonsoft.Json.Linq.JTokenType.String)
                    {
                        args.PointerType = (string)o["pointerType"];
                    }
                    if (o["pointerId"] != null && o["pointerId"].Type == Newtonsoft.Json.Linq.JTokenType.Integer)
                    {
                        args.PointerId = (int)o["pointerId"];
                    }
                    if (o["clientHeight"] != null)
                    {
                        args.ClientHeight = (double)o.GetValue("clientHeight");
                        args.ClientWidth = (double)o.GetValue("clientWidth");
                    }
                    if (o["hash"] != null && o["hash"].Type == Newtonsoft.Json.Linq.JTokenType.String)
                    {
                        args.Value = (string)o["hash"];
                    }
                }
                foreach (var h in handlers) {
                    h.Invoke (this, args);
                }
            }
            return true;
        }
    }

    class EventTargetJsonConverter : Newtonsoft.Json.JsonConverter
    {
        public override bool CanRead => false;

        public override void WriteJson (Newtonsoft.Json.JsonWriter writer, object value, Newtonsoft.Json.JsonSerializer serializer)
        {
            writer.WriteValue (((EventTarget)value).Id);
        }

        public override object ReadJson (Newtonsoft.Json.JsonReader reader, Type objectType, object existingValue, Newtonsoft.Json.JsonSerializer serializer)
        {
            throw new NotSupportedException ();
        }

        public override bool CanConvert (Type objectType)
        {
            return typeof (EventTarget).GetTypeInfo ().IsAssignableFrom (objectType.GetTypeInfo ());
        }
    }

    public delegate void TargetEventHandler (object sender, TargetEventArgs e);

    public class TargetEventArgs : EventArgs
    {
        public double OffsetX { get; set; }
        public double OffsetY { get; set; }
        public double ClientHeight { get; set; }
        public double ClientWidth { get; set; }
        public double ContentHeight { get; set; }
        public double ContentWidth { get; set; }
        public double ScrollX { get; set; }
        public double ScrollY { get; set; }
        /// <summary>The pointer's position in the browser window, for mouse and pointer events.</summary>
        public double ClientX { get; set; }
        public double ClientY { get; set; }
        /// <summary>"mouse", "touch" or "pen" for pointer events.</summary>
        public string PointerType { get; set; }
        /// <summary>The pointer of a pointer event, for setPointerCapture; -1 otherwise.</summary>
        public int PointerId { get; set; } = -1;
        public string Value { get; set; }
    }
}
