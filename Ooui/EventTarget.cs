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
                var args = TargetEventArgs.FromValue (message.Value);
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
        /// <summary>The listening element's box in the window (left, top, width, height), for mouse, pointer and drag events.</summary>
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        /// <summary>The button that changed (0 primary, 1 middle, 2 secondary) and the buttons held, as in the DOM.</summary>
        public int Button { get; set; }
        public int Buttons { get; set; }
        public bool CtrlKey { get; set; }
        public bool ShiftKey { get; set; }
        public bool AltKey { get; set; }
        public bool MetaKey { get; set; }
        /// <summary>The scroll amounts of a wheel event.</summary>
        public double DeltaX { get; set; }
        public double DeltaY { get; set; }
        /// <summary>The address an iframe loaded, for its load event.</summary>
        public string Url { get; set; }
        /// <summary>The event's raw value: the detail of a custom event, the fields of any other.</summary>
        public object Detail { get; set; }

        /// <summary>Reads a field of the event's value as a string (null when it is missing).</summary>
        public string GetString (string name)
        {
            var field = Field (Detail, name);
            if (field is Newtonsoft.Json.Linq.JValue jv) field = jv.Value;
            if (field == null) return null;
            if (field is string text) return text;
            if (field is Newtonsoft.Json.Linq.JToken token) return token.ToString (Newtonsoft.Json.Formatting.None);
            if (field is IFormattable formattable) return formattable.ToString (null, System.Globalization.CultureInfo.InvariantCulture);
            return field.ToString ();
        }

        static object Field (object value, string name)
        {
            switch (value) {
                case Newtonsoft.Json.Linq.JObject o:
                    return o[name];
                case System.Collections.IDictionary d:
                    return d.Contains (name) ? d[name] : null;
                default:
                    return null;
            }
        }

        static bool TryDouble (object value, string name, out double number)
        {
            var field = Field (value, name);
            if (field is Newtonsoft.Json.Linq.JValue jv) field = jv.Value;
            switch (field) {
                case double d: number = d; return true;
                case float f: number = f; return true;
                case long l: number = l; return true;
                case int i: number = i; return true;
                case decimal m: number = (double)m; return true;
                default: number = 0; return false;
            }
        }

        static bool Bool (object value, string name)
        {
            var field = Field (value, name);
            if (field is Newtonsoft.Json.Linq.JValue jv) field = jv.Value;
            return field is bool b && b;
        }

        /// <summary>Builds the arguments from an event message's value.</summary>
        public static TargetEventArgs FromValue (object value)
        {
            var args = new TargetEventArgs { Value = value as string, Detail = value };
            if (value is Newtonsoft.Json.Linq.JValue scalar && scalar.Value is string text)
                args.Value = text;
            if (!(value is Newtonsoft.Json.Linq.JObject) && !(value is System.Collections.IDictionary))
                return args;
            if (value is System.Collections.IDictionary)
                args.Value = Field (value, "key") as string;
            if (TryDouble (value, "scrollLeft", out var scrollLeft) && TryDouble (value, "scrollTop", out var scrollTop) &&
                TryDouble (value, "scrollWidth", out var scrollWidth) && TryDouble (value, "scrollHeight", out var scrollHeight)) {
                args.ScrollX = scrollLeft;
                args.ScrollY = scrollTop;
                args.ContentWidth = scrollWidth;
                args.ContentHeight = scrollHeight;
            }
            if (TryDouble (value, "offsetX", out var offsetX) && TryDouble (value, "offsetY", out var offsetY)) {
                args.OffsetX = offsetX;
                args.OffsetY = offsetY;
            }
            if (TryDouble (value, "clientX", out var clientX) && TryDouble (value, "clientY", out var clientY)) {
                args.ClientX = clientX;
                args.ClientY = clientY;
            }
            args.PointerType = args.GetString ("pointerType");
            if (TryDouble (value, "pointerId", out var pointerId))
                args.PointerId = (int)pointerId;
            if (TryDouble (value, "clientHeight", out var clientHeight) && TryDouble (value, "clientWidth", out var clientWidth)) {
                args.ClientHeight = clientHeight;
                args.ClientWidth = clientWidth;
            }
            if (TryDouble (value, "left", out var left) && TryDouble (value, "top", out var top) &&
                TryDouble (value, "width", out var width) && TryDouble (value, "height", out var height)) {
                args.Left = left;
                args.Top = top;
                args.Width = width;
                args.Height = height;
            }
            if (TryDouble (value, "button", out var button)) args.Button = (int)button;
            if (TryDouble (value, "buttons", out var buttons)) args.Buttons = (int)buttons;
            args.CtrlKey = Bool (value, "ctrlKey");
            args.ShiftKey = Bool (value, "shiftKey");
            args.AltKey = Bool (value, "altKey");
            args.MetaKey = Bool (value, "metaKey");
            if (TryDouble (value, "deltaX", out var deltaX)) args.DeltaX = deltaX;
            if (TryDouble (value, "deltaY", out var deltaY)) args.DeltaY = deltaY;
            args.Url = args.GetString ("url");
            var hash = args.GetString ("hash");
            if (hash != null)
                args.Value = hash;
            return args;
        }
    }
}
