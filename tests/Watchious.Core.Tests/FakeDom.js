"use strict";

// What preview.js needs of a browser, for PreviewGoldenTests. Its elements only keep what the page writes to them.

const window = globalThis;
const location = { search: "", href: "http://localhost/", protocol: "http:" };
const console = { info() {}, warn: (message) => window.warnings.push(message) };
const performance = { now: () => 0 };
window.warnings = [];
window.setTimeout = () => 0;
window.clearTimeout = () => { };
window.setInterval = () => 0;
window.addEventListener = () => {};

// Never loads.
window.Image = class {};

const textTags = new Set(["button", "input", "select", "option"]);

class FakeElement {
    constructor(tag, id) {
        this.tag = tag;
        this.id = id;
        this.childNodes = [];
        this.attributes = {};
        this.dataset = {};
        this.style = {
            setProperty(name, value) {
                this[name] = value;
            },
        };
        this.className = "";
        this.classList = {
            contains: (name) => this.classes.includes(name),
            add: (...names) => (this.className = [...new Set([...this.classes, ...names])].join(" ")),
            remove: (...names) => (this.className = this.classes.filter((name) => !names.includes(name)).join(" ")),
            toggle: (name, isOn = !this.classes.includes(name)) => this.classList[isOn ? "add" : "remove"](name),
        };
        this.parentNode = null;
        // As in a browser, where these are texts: an element that is kept under one of these names is lost.
        for (const name of textTags.has(tag) ? ["title", "value"] : ["title"]) {
            let text = "";
            Object.defineProperty(this, name, { get: () => text, set: (value) => (text = String(value)) });
        }
        if (tag === "input") {
            // Of every <input> in a browser, so no sign of a Picker.
            this.select = () => {};
        }
        if (tag === "select") {
            this.selectedIndex = 0;
            Object.defineProperty(this, "options", { get: () => this.childNodes });
        }
    }

    get children() {
        return this.childNodes.filter((child) => child instanceof FakeElement);
    }

    get classes() {
        return this.className.split(" ").filter((name) => name !== "");
    }

    append(...children) {
        for (const child of children) {
            this.insertBefore(child, null);
        }
    }

    insertBefore(child, next) {
        child.remove();
        this.childNodes.splice(next ? this.childNodes.indexOf(next) : this.childNodes.length, 0, child);
        child.parentNode = this;
    }

    remove() {
        this.parentNode?.childNodes.splice(this.parentNode.childNodes.indexOf(this), 1);
        this.parentNode = null;
    }

    replaceChildren(...children) {
        [...this.childNodes].forEach((child) => child.remove());
        this.append(...children);
    }

    addEventListener() {}

    setAttribute(name, value) {
        this.attributes[name] = String(value);
    }

    removeAttribute(name) {
        delete this.attributes[name];
    }

    // Nothing has a size here, so nothing to measure.
    querySelectorAll() {
        return [];
    }

    getContext() {
        return { measureText: (text) => ({ width: text.length * 9 }) };
    }

    getBoundingClientRect() {
        return { left: 0, top: 0, right: 0, height: 0 };
    }
}

const elementsById = new Map();
const document = {
    body: new FakeElement("body"),
    activeElement: null,
    addEventListener() {},
    createElement: (tag) => new FakeElement(tag),
    createElementNS: (namespace, tag) => new FakeElement(tag),
    createTextNode: () => new FakeElement("#text"),
    querySelector: () => document.getElementById("screen"),
    getElementById(id) {
        if (!elementsById.has(id)) {
            elementsById.set(id, new FakeElement("div", id));
        }
        return elementsById.get(id);
    },
};

class URLSearchParams {
    toString() {
        return "";
    }

    get(name) {
        return name === "platform" ? window.testPlatform : null;
    }
}

class URL {
    constructor(path) {
        this.path = path;
    }
}

class TextDecoder {
    decode(bytes) {
        return window.decodeUtf8(bytes);
    }
}

const WheelEvent = { DOM_DELTA_PIXEL: 0, DOM_DELTA_LINE: 1 };

class WebSocket {
    static OPEN = 1;

    constructor() {
        window.testSocket = this;
        this.sent = [];
    }

    send(message) {
        this.sent.push(JSON.parse(message));
    }
}

// Which attributes preview.js reads of which controls: "Label.Style". It keeps a control's attributes in a Map.
const readAttributes = new Set();
globalThis.Map = class extends Map {
    get(key) {
        const nodes = window.watchiousPreview?.nodes.values() ?? [];
        const node = [...nodes].find((candidate) => candidate.attributes === this);
        if (node) {
            readAttributes.add(`${node.type}.${key}`);
        }
        return super.get(key);
    }
};
window.readAttributeNames = () => [...readAttributes].join("\n");

// Null when the page applied the batch, else its reason.
window.applyBatch = (buffer) => {
    window.testSocket.onmessage({ data: buffer });
    return window.testSocket.sent.pop().failed ?? null;
};

window.turnCrowns = () => {
    for (const node of window.watchiousPreview.nodes.values()) {
        node.element.onwheel?.({ preventDefault() {}, deltaMode: WheelEvent.DOM_DELTA_PIXEL, deltaY: 100 });
    }
};

window.describeTree = () => {
    const quote = (text) => `"${text.replace(/\\/g, "\\\\").replace(/\n/g, "\\n").replace(/\r/g, "\\r").replace(/\t/g, "\\t").replace(/"/g, "\\\"")}"`;
    const describe = (node, indent) => {
        const text = node.text === null ? "" : ` ${quote(node.text)}`;
        const attributes = [...node.attributes].sort(([a], [b]) => (a < b ? -1 : 1)).map(([name, value]) => ` ${name}=${quote(value)}`);
        const events = [...node.events].sort(([a], [b]) => (a < b ? -1 : 1)).map(([name, id]) => ` @${name}=${id}`);
        return [`${indent}${node.id} ${node.type}${text}${attributes.join("")}${events.join("")}`,
            ...node.children.flatMap((child) => describe(child, `${indent}  `))];
    };
    return describe(window.watchiousPreview.root, "").join("\n");
};
