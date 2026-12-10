// Ooui v1.0.0

var debug = false;

let nodes = {};
let hasText = {};

let socket = null;
let wasmSend = null;

let lastRootElementPath = "";

function send (json) {
    if (debug) console.log ("Send", json);
    if (socket != null) {
        socket.send (json);
    }
    else if (wasmSend != null) {
        wasmSend (json);
    }
}

const mouseEvents = {
    click: true,
    dblclick: true,
    mousedown: true,
    mouseenter: true,
    mouseleave: true,
    mousemove: true,
    mouseout: true,
    mouseover: true,
    mouseup: true,
    wheel: true,
    pointerdown: true,
    pointermove: true,
    pointerup: true,
    pointercancel: true,
    // Listening for contextmenu means the app shows its own menu, so the browser's is suppressed.
    contextmenu: true,
};

// HTML5 drag and drop. A drop target carries data-ooui-drop: the browser only drops on an element whose
// dragover is cancelled, and that has to happen right away, not after a round trip to the app.
const dragEvents = {
    dragstart: true,
    dragend: true,
    dragenter: true,
    dragover: true,
    dragleave: true,
    drop: true,
};

// Custom events whose detail is the event's value (iframe results, HybridWebView messages, ...).
const detailEvents = {
    oouievalresult: true,
    oouihybrid: true,
    oouiframe: true,
    oouiaccelerator: true,
};

// Keyboard accelerators of a menu bar: the element lists them in data-ooui-accelerators ("alt+n f1"); a match is
// reported to it as an oouiaccelerator event, and the browser's own meaning of the keys is suppressed.
document.addEventListener ("keydown", function (e) {
    if (e.repeat || !e.key) return;
    const owners = document.querySelectorAll ("[data-ooui-accelerators]");
    if (owners.length === 0) return;
    const parts = [];
    if (e.ctrlKey) parts.push ("ctrl");
    if (e.altKey) parts.push ("alt");
    if (e.shiftKey) parts.push ("shift");
    if (e.metaKey) parts.push ("meta");
    // With Alt held, e.key can be a composed character (Alt+N is "˜" on a Mac): the physical key decides.
    let key = e.key.toLowerCase ();
    if (e.code && /^Key[A-Z]$/.test (e.code)) key = e.code.substring (3).toLowerCase ();
    else if (e.code && /^Digit[0-9]$/.test (e.code)) key = e.code.substring (5);
    parts.push (key);
    const combo = parts.join ("+");
    for (const owner of owners) {
        if (owner.closest ("[inert]")) continue;
        if (owner.getAttribute ("data-ooui-accelerators").split (" ").indexOf (combo) >= 0) {
            e.preventDefault ();
            owner.dispatchEvent (new CustomEvent ("oouiaccelerator", { detail: { key: combo } }));
            return;
        }
    }
}, true);

const inputEvents = {
    input: true,
    change: true,
    keyup: true,
};

const elementEvents = {
    load: true,
    // Sent by a ResizeObserver: the element's size, when it is first laid out and after every change.
    oouiresize: true
}

const resizeObserver = typeof ResizeObserver === "function"
    ? new ResizeObserver (entries => {
        for (const entry of entries)
            entry.target.dispatchEvent (new CustomEvent ("oouiresize"));
    })
    : null;

// Replays a drawing recorded by Ooui.Maui's BrowserCanvas in one call: the canvas takes its layout size times
// the device pixel ratio, so lines stay sharp, and draws in CSS pixels.
const oouiImages = new Map ();

HTMLCanvasElement.prototype.oouiDraw = function (commands) {
    this.__oouiCommands = commands;
    const ratio = window.devicePixelRatio || 1;
    const width = Math.max (1, Math.round (this.clientWidth * ratio));
    const height = Math.max (1, Math.round (this.clientHeight * ratio));
    if (this.width !== width) this.width = width;
    if (this.height !== height) this.height = height;
    const ctx = this.getContext ("2d");
    ctx.setTransform (1, 0, 0, 1, 0, 0);
    ctx.clearRect (0, 0, width, height);
    ctx.setTransform (ratio, 0, 0, ratio, 0, 0);
    ctx.save ();
    const family = getComputedStyle (this).fontFamily || "sans-serif";
    for (const c of commands) {
        switch (c[0]) {
            case "set": ctx[c[1]] = c[2]; break;
            case "dash": ctx.setLineDash (c[1]); ctx.lineDashOffset = c[2]; break;
            case "font": ctx.font = c[1].replace ("inherit", family); break;
            case "linearGradient":
            case "radialGradient": {
                const g = c[0] === "linearGradient"
                    ? ctx.createLinearGradient (c[1], c[2], c[3], c[4])
                    : ctx.createRadialGradient (c[1], c[2], c[3], c[4], c[5], c[6]);
                for (const stop of c[c.length - 1]) g.addColorStop (stop[0], stop[1]);
                ctx.fillStyle = g;
                break;
            }
            case "clipOut":
                ctx.beginPath ();
                ctx.rect (0, 0, this.clientWidth, this.clientHeight);
                ctx.rect (c[1], c[2], c[3], c[4]);
                ctx.clip ("evenodd");
                break;
            case "image": {
                // Decoded once per source; a drawing that needs an image still loading is replayed when it has loaded.
                const cache = oouiImages;
                let img = cache.get (c[1]);
                if (!img) {
                    img = new Image ();
                    img.src = c[1];
                    cache.set (c[1], img);
                }
                if (img.complete && img.naturalWidth > 0) {
                    ctx.drawImage (img, c[2], c[3], c[4], c[5]);
                }
                else if (!img.complete) {
                    const canvas = this;
                    img.addEventListener ("load", function () {
                        if (canvas.__oouiCommands === commands) canvas.oouiDraw (commands);
                    }, { once: true });
                }
                break;
            }
            case "reset":
                if (ctx.reset) ctx.reset ();
                ctx.setTransform (ratio, 0, 0, ratio, 0, 0);
                break;
            default:
                if (typeof ctx[c[0]] === "function") ctx[c[0]].apply (ctx, c.slice (1));
                break;
        }
    }
    ctx.restore ();
};

// Pointer capture for gestures (pan, pinch, swipe): an element with data-ooui-capture captures a pointer
// once it has moved a few pixels, so the gesture follows the finger outside the element, while a plain tap
// still reaches the child that was tapped.
document.addEventListener ("pointerdown", function (e) {
    const el = e.target && e.target.closest ? e.target.closest ("[data-ooui-capture]") : null;
    if (!el) return;
    const id = e.pointerId, sx = e.clientX, sy = e.clientY;
    function done () {
        document.removeEventListener ("pointermove", move, true);
        document.removeEventListener ("pointerup", done, true);
        document.removeEventListener ("pointercancel", done, true);
    }
    function move (ev) {
        if (ev.pointerId !== id) return;
        if (Math.abs (ev.clientX - sx) + Math.abs (ev.clientY - sy) < 8) return;
        try { el.setPointerCapture (id); } catch (_) { }
        done ();
    }
    document.addEventListener ("pointermove", move, true);
    document.addEventListener ("pointerup", done, true);
    document.addEventListener ("pointercancel", done, true);
}, true);

// Places a fixed element (a menu) at a point in the window, moved back inside the window when it would
// stick out on the right or at the bottom.
HTMLElement.prototype.oouiPlace = function (x, y) {
    this.style.position = "fixed";
    this.style.left = x + "px";
    this.style.top = y + "px";
    const r = this.getBoundingClientRect ();
    const left = Math.max (4, Math.min (x, window.innerWidth - r.width - 4));
    const top = Math.max (4, Math.min (y, window.innerHeight - r.height - 4));
    this.style.left = left + "px";
    this.style.top = top + "px";
    const first = this.querySelector ("[role=menuitem]:not([aria-disabled=true])");
    if (first) first.focus ();
};

// Places a fixed element below another one (a menu bar's menu below its item).
HTMLElement.prototype.oouiPlaceBelow = function (anchor) {
    const r = anchor.getBoundingClientRect ();
    this.oouiPlace (r.left, r.bottom);
};

// Runs a script in a frame and reports the result back as an oouievalresult event. A string comes back
// as it is, anything else as JSON; json: true always stringifies (HybridWebView's contract). Frames from
// another origin cannot be scripted: their result is an error.
HTMLIFrameElement.prototype.oouiEval = function (id, script, json) {
    let result = null, error = null;
    try {
        const value = this.contentWindow.eval (script);
        result = value === undefined ? null
            : json ? JSON.stringify (value)
            : typeof value === "string" ? value : JSON.stringify (value);
    }
    catch (e) {
        error = String ((e && e.message) || e);
    }
    this.dispatchEvent (new CustomEvent ("oouievalresult", { detail: { id: id, result: result, error: error } }));
};

// Same-origin documents in a WebView report link clicks before they navigate, so the app's Navigating
// handler can cancel them; the app then navigates the frame itself.
HTMLIFrameElement.prototype.oouiWatchLinks = function () {
    const frame = this;
    let doc;
    try { doc = frame.contentDocument; } catch (_) { return; }
    if (!doc || doc.__oouiWatched) return;
    doc.__oouiWatched = true;
    doc.addEventListener ("click", function (e) {
        const a = e.target && e.target.closest ? e.target.closest ("a[href]") : null;
        if (!a || e.defaultPrevented || a.target === "_blank" || e.button !== 0 || e.ctrlKey || e.metaKey) return;
        const href = a.getAttribute ("href");
        if (!href || href[0] === "#" || /^javascript:/i.test (href)) return;
        e.preventDefault ();
        frame.dispatchEvent (new CustomEvent ("oouiframe", { detail: { kind: "navigating", url: a.href } }));
    });
};

// HybridWebView: loads the app's page as srcdoc, so a shim runs before the page's own scripts. The shim plays
// the part of WebView2's window.chrome.webview for MAUI's own hybridwebview.js (inlined in place of its
// script tag) and answers its InvokeDotNet requests through the app instead of a web server.
function oouiHybridShim () {
    const frame = window.frameElement;
    const listeners = [];
    const pending = {};
    let next = 0;
    window.chrome = window.chrome || {};
    window.chrome.webview = {
        addEventListener: function (type, handler) { if (type === "message") listeners.push (handler); },
        postMessage: function (message) {
            frame.dispatchEvent (new CustomEvent ("oouihybrid", { detail: { kind: "message", message: decodeURIComponent (message) } }));
        },
    };
    window.__oouiHybridDeliver = function (message) {
        for (const listener of listeners) listener ({ data: encodeURIComponent (message) });
    };
    window.__oouiHybridReply = function (id, body) {
        const resolve = pending[id];
        delete pending[id];
        if (resolve) resolve (new Response (body, { headers: { "Content-Type": "application/json" } }));
    };
    const realFetch = window.fetch.bind (window);
    window.fetch = function (input, init) {
        const url = typeof input === "string" ? input : (input && input.url) || "";
        if (url.indexOf ("__hwvInvokeDotNet") >= 0) {
            const id = String (++next);
            return new Promise (function (resolve) {
                pending[id] = resolve;
                frame.dispatchEvent (new CustomEvent ("oouihybrid", { detail: { kind: "invoke", id: id, body: (init && init.body) || "" } }));
            });
        }
        return realFetch (input, init);
    };
    window.addEventListener ("DOMContentLoaded", function () {
        frame.dispatchEvent (new CustomEvent ("oouihybrid", { detail: { kind: "ready" } }));
    });
}

HTMLIFrameElement.prototype.oouiHybridLoad = function (url, bridge) {
    const frame = this;
    const base = new URL (url, document.baseURI).href;
    const inline = "<script>" + bridge.replace (/<\/script/gi, "<\\/script") + "<\/script>";
    fetch (base)
        .then (function (r) { if (!r.ok) throw new Error (r.status + " " + r.statusText); return r.text (); })
        .catch (function (e) { return "<!DOCTYPE html><html><head></head><body><p>HybridWebView could not load " + base + ": " + e.message + "</p></body></html>"; })
        .then (function (html) {
            const head = "<base href=\"" + base + "\"><script>(" + oouiHybridShim.toString () + ") ();<\/script>";
            const tag = /<script[^>]*src=["'][^"']*_framework\/hybridwebview\.js["'][^>]*>\s*<\/script>/i;
            let placed = false;
            if (tag.test (html)) { html = html.replace (tag, function () { return inline; }); placed = true; }
            const opening = /<head[^>]*>/i;
            html = opening.test (html)
                ? html.replace (opening, function (m) { return m + head + (placed ? "" : inline); })
                : head + (placed ? "" : inline) + html;
            frame.srcdoc = html;
        });
};

HTMLIFrameElement.prototype.oouiHybridPost = function (message) {
    const w = this.contentWindow;
    if (w && w.__oouiHybridDeliver) w.__oouiHybridDeliver (message);
};

HTMLIFrameElement.prototype.oouiHybridReply = function (id, body) {
    const w = this.contentWindow;
    if (w && w.__oouiHybridReply) w.__oouiHybridReply (id, body);
};

function pointerValue (e, node) {
    const r = node.getBoundingClientRect ();
    const v = {
        offsetX: e.offsetX,
        offsetY: e.offsetY,
        // Relative to the window: unlike offsetX it does not jump when the pointer crosses a child.
        clientX: e.clientX,
        clientY: e.clientY,
        pointerType: e.pointerType || "mouse",
        pointerId: e.pointerId === undefined ? -1 : e.pointerId,
        // The listening element's box, so positions can be made relative to it.
        left: r.left,
        top: r.top,
        width: r.width,
        height: r.height,
        button: e.button,
        buttons: e.buttons,
        ctrlKey: e.ctrlKey,
        shiftKey: e.shiftKey,
        altKey: e.altKey,
        metaKey: e.metaKey,
    };
    if (e.type === "wheel") {
        v.deltaX = e.deltaX;
        v.deltaY = e.deltaY;
        v.deltaMode = e.deltaMode;
    }
    return v;
}

function getSize () {
    return {
        height: window.innerHeight,
        width: window.innerWidth
    };
}

function setCookie (name, value, days) {
    var expires = "";
    if (days) {
        var date = new Date ();
        date.setTime(date.getTime () + (days*24*60*60*1000));
        expires = "; expires=" + date.toUTCString();
    }
    document.cookie = name + "=" + (value || "")  + expires + "; path=/";
}

function saveSize (s) {
    setCookie ("oouiWindowWidth", s.width, 7);
    setCookie ("oouiWindowHeight", s.height, 7);
}

function navigationState () {
    return {
        href: window.location.href,
        hash: window.location.hash
    };
}

function initializeNavigation() {
    monitorHashChanged();
    const em = {
        m: "event",
        id: "window",
        k: "hashchange",
        v: navigationState ()
    };
    const ems = JSON.stringify(em);
    send(ems);
    if (debug) console.log("Event", em);

    // The server learns the viewport size right away, not only after the first resize.
    const size = getSize ();
    saveSize (size);
    send (JSON.stringify ({ m: "event", id: "window", k: "resize", v: size }));
}

let isWindowLoaded = false;
window.addEventListener("load", function () {
    connectWebSocket();
    isWindowLoaded = true;
});

// Main entrypoint
function ooui(rootElementPath) {
    lastRootElementPath = rootElementPath;
    if (isWindowLoaded) {
        connectWebSocket();
    }
}

let reloadTryCount = 0;
let reloadRequestTime = 0;
function reloadSocket() {
    const now = (new Date()).getTime ();
    if (now - reloadRequestTime > 0) {
        reloadRequestTime = now + 100;
        reloadTryCount++;
        window.setTimeout(function () {
            connectWebSocket();
        }, 10);
    }
}

function connectWebSocket() {
    rootElementPath = lastRootElementPath;
    if (rootElementPath.length === 0)
        return;
    // In WebAssembly mode the page already talks to the runtime, there is no server to connect to.
    if (wasmSend != null)
        return;

    console.log("Initializing Ooui web socket");

    if (reloadTryCount > 0) {
        let $body = getBodyNode();
        while ($body.firstChild)
            $body.removeChild($body.lastChild);
        nodes = {};
        hasText = {};
    }

    var initialSize = getSize ();
    saveSize (initialSize);

    var wsArgs = (rootElementPath.indexOf("?") >= 0 ? "&" : "?") +
        "w=" + initialSize.width + "&h=" + initialSize.height;

    var proto = "ws";
    if (location.protocol == "https:") {
        proto = "wss";
    }

    socket = new WebSocket (proto + "://" + document.location.host + rootElementPath + wsArgs, "ooui");

    let socketOpened = false;

    socket.addEventListener ("open", function (event) {
        console.log("Web socket opened");
        socketOpened = true;
        initializeNavigation();
    });

    socket.addEventListener ("error", function (event) {
        console.error ("Web socket error", event);
    });

    socket.addEventListener ("close", function (event) {
        //console.error("Web socket close", event);
        if (socketOpened) {
            reloadSocket();
        }
    });

    socket.addEventListener("message", function (event) {
        const messages = JSON.parse (event.data);
        if (debug) console.log("Messages", messages);
        if (Array.isArray (messages)) {
            messages.forEach (function (m) {
                // console.log('Raw value from server', m.v);
                m.v = fixupValue (m.v);
                processMessage (m);
            });
        }
    });

    console.log("Web socket created");

    monitorSizeChanges (1000/10);
}

function monitorHashChanged() {
    function hashChangeHandler() {
        const em = {
            m: "event",
            id: "window",
            k: "hashchange",
            v: navigationState ()
        };
        const ems = JSON.stringify(em);
        send(ems);
        if (debug) console.log("Event", em);
    }

    window.addEventListener("hashchange", hashChangeHandler, false);
}

function monitorSizeChanges (millis)
{
    var resizeTimeout;
    function resizeThrottler() {
        if (!resizeTimeout) {
            resizeTimeout = setTimeout(function() {
                resizeTimeout = null;
                resizeHandler();            
            }, millis);
        }
    }

    function resizeHandler() {
        const em = {
            m: "event",
            id: "window",
            k: "resize",
            v: getSize (),
        };
        saveSize (em.v);
        const ems = JSON.stringify (em);
        send (ems);
        if (debug) console.log ("Event", em);
    }

    window.addEventListener("resize", resizeThrottler, false);
}

const keyboardEvents = {
    keydown: true,
    keypress: true,
};

const scrollEvents = {
    scroll: true,
};

function getBodyNode() {
    const bodyNode = document.getElementById("ooui-body");
    return bodyNode || document.body;
}

function getNode (id) {
    switch (id) {
        case "window": return window;
        case "document": return document;
        case "document.body": return getBodyNode();
        default: return nodes[id];
    }
}

function getOrCreateElement (id, tagName) {
    var e = document.getElementById (id);
    if (e) {
        if (e.firstChild && e.firstChild.nodeType == Node.TEXT_NODE)
            hasText[e.id] = true;
        return e;
    }
    return document.createElement (tagName);
}

function msgCreate (m) {
    const id = m.id;
    const tagName = m.k;
    const node = tagName === "#text" ?
        document.createTextNode ("") :
        getOrCreateElement (id, tagName);
    if (tagName !== "#text")
        node.id = id;
    nodes[id] = node;
    if (debug) console.log ("Created node", node);
}

function msgSet (m) {
    const id = m.id;
    const node = getNode (id);
    if (!node) {
        console.error ("Unknown node id", m);
        return;
    }
    const parts = m.k.split(".");
    let o = node;
    for (let i = 0; i < parts.length - 1; i++) {
        o = o[parts[i]];
    }
    const lastPart = parts[parts.length - 1];
    const value = lastPart === "htmlFor" ? m.v.id : m.v;
    if (parts.length === 2 && parts[0] === "style" && lastPart.startsWith("--")) {
        // Custom properties are not fields of the style object.
        if (value === "" || value === null) o.removeProperty(lastPart); else o.setProperty(lastPart, value);
    }
    else {
        o[lastPart] = value;
    }
    if (debug) console.log ("Set", node, parts, value);
}

function msgSetAttr (m) {
    const id = m.id;
    const node = getNode (id);
    if (!node) {
        console.error ("Unknown node id", m);
        return;
    }
    node.setAttribute(m.k, m.v);
    if (m.k === "value" && ("value" in node)) {
        node.value = m.v;
    }
    else if (m.k === "checked" && ("checked" in node)) {
        node.checked = true;
    }
    if (debug) console.log ("SetAttr", node, m.k, m.v);
}

function msgRemAttr (m) {
    const id = m.id;
    const node = getNode (id);
    if (!node) {
        console.error ("Unknown node id", m);
        return;
    }
    node.removeAttribute(m.k);
    if (m.k === "checked" && ("checked" in node)) {
        node.checked = false;
    }
    if (debug) console.log ("RemAttr", node, m.k);
}

function getCallerProperty(target, accessorStr) {
    const arr = accessorStr.split('.');
    var caller = target; 
    var property = target;
    arr.forEach(function (v) {
        caller = property;
        property = caller[v];
    });
    return [caller, property];
}

function msgCall (m) {
    const id = m.id;
    const node = getNode (id);
    if (!node) {
        console.error ("Unknown node id", m);
        return;
    }
    const target = node;
    if (m.k === "insertBefore" && m.v[0].nodeType == Node.TEXT_NODE && m.v[1] == null && hasText[id]) {
        // Text is already set so it clear it first
        if (target.firstChild)
            target.removeChild (target.firstChild);
        delete hasText[id];
    }
    if (m.k === "removeChild" && m.v[0] && m.v[0].parentNode !== target) {
        // Already gone (or moved elsewhere): removing it again would throw NotFoundError.
        return;
    }
    //const f = target[m.k];
    const f = getCallerProperty(target, m.k);
    if (debug) console.log ("Call", node, f, m.v);
    let r;
    if (m.k === "setPointerCapture" || m.k === "releasePointerCapture") {
        // The pointer may be gone by the time the app's answer arrives.
        try { r = f[1].apply (f[0], m.v); } catch (_) { return; }
    }
    else {
        r = f[1].apply (f[0], m.v);
    }
    if (typeof m.rid === 'string' || m.rid instanceof String) {
        nodes[m.rid] = r;
    }
}

function msgListen (m) {
    const node = getNode (m.id);
    if (!node) {
        console.error ("Unknown node id", m);
        return;
    }
    if (debug) console.log ("Listen", node, m.k);
    if (m.k === "oouiresize" && resizeObserver)
        resizeObserver.observe (node);
    node.addEventListener(m.k, function (e) {
        if (m.k === "contextmenu" || (m.k === "drop") || (m.k === "dragover" && node.hasAttribute ("data-ooui-drop")))
            e.preventDefault ();
        if (m.k === "wheel" && e.ctrlKey && node.hasAttribute ("data-ooui-pinch"))
            e.preventDefault ();
        if (m.k === "dragstart" && e.dataTransfer) {
            e.dataTransfer.effectAllowed = "copyMove";
            e.dataTransfer.setData ("text/plain", node.getAttribute ("data-ooui-drag-text") || "");
        }
        if (m.k === "dragover") {
            // Fired many times a second while hovering: the app hears about it at most every 150 ms.
            const now = Date.now ();
            if (node.__oouiDragOverAt && now - node.__oouiDragOverAt < 150) return;
            node.__oouiDragOverAt = now;
        }
        if ((m.k === "dragenter" || m.k === "dragleave") && e.relatedTarget && node.contains (e.relatedTarget))
            return; // moving between children of the same target
        const em = {
            m: "event",
            id: m.id,
            k: m.k,
        };
        if (inputEvents[m.k]) {
            em.v = (node.tagName === "INPUT" && (node.type === "checkbox" || node.type === "radio")) ?
                node.checked :
                node.value;
        }
        else if (mouseEvents[m.k] || dragEvents[m.k]) {
            em.v = pointerValue (e, node);
            if (m.k === "drop" && e.dataTransfer) {
                try { em.v.text = e.dataTransfer.getData ("text/plain"); } catch (_) { }
            }
        }
        else if (detailEvents[m.k]) {
            em.v = e.detail;
        }
        else if (m.k === "load" && node.tagName === "IFRAME") {
            let url = node.src;
            try { url = node.contentWindow.location.href; } catch (_) { }
            em.v = { url: url };
        }
        else if (keyboardEvents[m.k]) {
            em.v = e.key;
        }
        else if (scrollEvents[m.k]) {
            em.v = {
                scrollLeft: node.scrollLeft,
                scrollTop: node.scrollTop,
                scrollWidth: node.scrollWidth,
                scrollHeight: node.scrollHeight,
                clientWidth: node.clientWidth,
                clientHeight: node.clientHeight
            };
        }
        else if (elementEvents[m.k]) {
            em.v = {
                clientHeight: node.clientHeight,
                clientWidth: node.clientWidth
            }
        }
        const ems = JSON.stringify (em);
        send (ems);
        if (debug) console.log ("Event", em);
        if (em.k === "submit")
            e.preventDefault ();
    });
}

function processMessage (m) {
    switch (m.m) {
        case "nop":
            break;
        case "create":
            msgCreate (m);
            break;
        case "set":
            msgSet (m);
            break;
        case "setAttr":
            msgSetAttr (m);
            break;
        case "remAttr":
            msgRemAttr (m);
            break;
        case "call":
            msgCall (m);
            break;
        case "listen":
            msgListen (m);
            break;
        default:
            console.error ("Unknown message type", m.m, m);
    }
}

function fixupValue (v) {
    var x, n;
    if (Array.isArray (v)) {
        for (x in v) {
            v[x] = fixupValue (v[x]);
        }
        return v;
    }
    else if (typeof v === 'string' || v instanceof String) {
        if ((v.length > 1) && (v[0] === "\u2999")) {
            // console.log("V", v);
            return getNode (v);
        }
    }
    else if (!!v && v.hasOwnProperty("id") && v.hasOwnProperty("k")) {
        return fixupValue(v["id"])[v["k"]];
    }
    return v;
}


// == WebAssembly Support ==
//
// When Ooui runs entirely in the browser (net11.0-browser / dotnet.native.wasm) there is no
// web socket. The .NET side pushes serialized messages through the JSImport binding
// "globalThis.oouiWasm.receiveMessages", and the page pushes user input back through the
// [JSExport] methods handed to oouiWasm.start.

const oouiWasm = {
    sessionId: null,
    exports: null,
    started: false,

    // Called by the host page once the .NET runtime is up and the exports are available.
    // exports must provide StartSession(sessionId, path, size) and ReceiveMessageJson(sessionId, json).
    start (exports, sessionId) {
        if (this.started)
            return;
        this.exports = exports;
        this.sessionId = sessionId || "main";

        // Register the receive path before starting the session so that the very first
        // messages (document.body appendChild) can already be delivered.
        this.started = true;
        wasmSend = function (json) {
            exports.ReceiveMessageJson (oouiWasm.sessionId, json);
        };

        const size = getSize ();
        saveSize (size);
        lastRootElementPath = "/";
        exports.StartSession (this.sessionId, "/", Math.round (size.width) + " " + Math.round (size.height));

        initializeNavigation ();
        monitorSizeChanges (1000 / 30);

        const loading = document.getElementById ("loading");
        if (loading)
            loading.hidden = true;
    },

    // Called from .NET: receives a JSON array of messages created by the server side session.
    receiveMessages (sessionId, json) {
        if (debug) console.log ("WebAssembly Receive", json);
        if (!json)
            return;
        const messages = JSON.parse (json);
        for (let i = 0; i < messages.length; i++) {
            const m = messages[i];
            m.v = fixupValue (m.v);
            processMessage (m);
        }
    },
};

globalThis.oouiWasm = oouiWasm;