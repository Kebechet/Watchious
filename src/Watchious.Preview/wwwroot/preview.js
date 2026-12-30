"use strict";

// A third Watchious host, next to SwiftUI and Compose: it applies the same protocol v3 patches (see Watchious.Core's
// Protocol/PatchOperation.cs) to a node tree, and keeps one DOM element per node. The preview page runs an app of its
// own; the inspector page (inspector.html) mirrors an app running on a watch and reports to inspector.js.

const platform = new URLSearchParams(location.search).get("platform") === "watchos" ? "watchos" : "wearos";
const isInspector = document.body.dataset.mode === "inspector";
const hooks = window.watchiousInspector ?? {};
// Between two controls. An Apple Watch's depends on its size (controlSizes), and in a column also on the two controls (spaceOut).
const defaultGap = platform === "watchos" ? "var(--control-gap)" : "4px";
const defaultColumnGap = platform === "watchos" ? "0px" : "4px";
document.getElementById(platform).classList.add("active");
const watch = document.getElementById("watch");
watch.classList.add(platform);
document.body.dataset.platform = platform;
// One of the watches of watches.html, which has the controls for all of them.
document.body.classList.toggle("frame", new URLSearchParams(location.search).get("frame") === "true");

// Wear OS's are Android Studio's watch emulators, in dp; Apple's are the watches of watchOS 27, in points, with the corners of
// their simulators and the margins that SwiftUI keeps there at the top, the sides and the bottom (estimated for 41 mm, 45 mm and
// Ultra 2). The page starts with the first one, which PreviewWatch.cs assumes too.
const watches = platform === "watchos" ? [
    { id: "46mm", name: "46 mm: Series 10 to 12", width: 208, height: 248, corner: 50, margins: [44.5, 15, 36] },
    { id: "40mm", name: "40 mm: SE 3", width: 162, height: 197, corner: 28, margins: [32.5, 9.5, 19], textSize: "Large" },
    { id: "41mm", name: "41 mm: Series 9", width: 176, height: 215, corner: 38.5, margins: [37, 12, 27], textSize: "Large" },
    { id: "42mm", name: "42 mm: Series 10 to 12", width: 187, height: 223, corner: 44, margins: [40, 13.5, 31], textSize: "Large" },
    { id: "44mm", name: "44 mm: SE 3", width: 184, height: 224, corner: 34, margins: [38, 11, 22] },
    { id: "45mm", name: "45 mm: Series 9", width: 198, height: 242, corner: 42.5, margins: [42, 13, 30] },
    { id: "ultra2", name: "49 mm: Ultra 2", width: 205, height: 251, corner: 54, margins: [46.5, 16, 38.5] },
    { id: "ultra4", name: "49 mm: Ultra 3 and 4", width: 211, height: 257, corner: 57, margins: [47.5, 16.5, 40] },
] : [
    { id: "large", name: "Large round: 227 dp", width: 227, height: 227, corner: 113.5, isRound: true },
    { id: "small", name: "Small round: 192 dp", width: 192, height: 192, corner: 96, isRound: true },
    { id: "square", name: "Square: 180 dp", width: 180, height: 180, corner: 0 },
    { id: "rectangular", name: "Rectangular: 201 x 238 dp", width: 201, height: 238, corner: 0 },
];
// The space between two controls, how high a button, the lowest row of a List, a ring, a bar, a stepper and its number are, the corners of
// rows and fields, and the buttons of a toolbar, as measured in the simulators of watchOS 27: SwiftUI has own sizes for each watch. Of the
// toolbar only 40 mm, 46 mm and Ultra 4 are measured, the others are between them.
const controlSizes = {
    "40mm": { gap: 4, button: 45, row: 44, ring: 42, bar: 11, stepper: 62, number: 47.5, corner: 9, toolbar: 30 },
    "41mm": { gap: 5, button: 48, row: 48, ring: 45, bar: 12, stepper: 65.5, number: 50.5, corner: 12, toolbar: 31.5 },
    "42mm": { gap: 5, button: 48, row: 51, ring: 45, bar: 12, stepper: 65.5, number: 50.5, corner: 13, toolbar: 32.5 },
    "44mm": { gap: 5, button: 51, row: 47, ring: 46.5, bar: 12.5, stepper: 65.5, number: 50.5, corner: 11.5, toolbar: 32.5 },
    "45mm": { gap: 5, button: 54, row: 51, ring: 50, bar: 13.5, stepper: 65.5, number: 50.5, corner: 13, toolbar: 34 },
    "46mm": { gap: 5, button: 52.5, row: 56, ring: 50, bar: 13.5, stepper: 65.5, number: 50.5, corner: 14, toolbar: 35 },
    ultra2: { gap: 5, button: 54, row: 57, ring: 50, bar: 13.5, stepper: 74, number: 57.5, corner: 15, toolbar: 36 },
    ultra4: { gap: 5, button: 55.5, row: 59, ring: 50, bar: 13.5, stepper: 74, number: 57.5, corner: 15.5, toolbar: 37 },
};
const watchPicker = document.getElementById("watches");
let shownWatch = watches.find((candidate) => candidate.id === new URLSearchParams(location.search).get("watch")) ?? watches[0];

// The text sizes in the watch's settings: what each makes of a text in the sizes of `from`. One between two of these is between theirs.
// Android enlarges small texts more than large ones (FontScaleConverterFactory; these are Wear OS's font scales 0.94 to 1.24), and
// Apple has a table for each size (Human Interface Guidelines, Typography).
const textSizes = platform === "watchos" ? {
    from: [14, 15, 16, 17, 20, 30, 38, 40],
    normal: "xLarge",
    sizes: [
        { id: "xSmall", to: [11, 12, 13, 14, 17, 24, 28, 30] },
        { id: "Small", to: [12, 13, 14, 15, 18, 26, 30, 32] },
        { id: "Large", to: [13, 14, 15, 16, 19, 28, 34, 36] },
        { id: "xLarge", to: [14, 15, 16, 17, 20, 30, 38, 40] },
        { id: "xxLarge", to: [15, 16, 17, 18, 21, 31, 39, 41] },
        { id: "xxxLarge", to: [16, 17, 18, 19, 22, 32, 40, 42] },
        { id: "AX1", to: [16, 17, 18, 21, 24, 34, 42, 44] },
        { id: "AX2", to: [17, 18, 19, 22, 25, 35, 43, 45] },
        { id: "AX3", to: [18, 19, 20, 23, 26, 36, 44, 46] },
    ],
} : {
    from: [8, 10, 12, 14, 18, 20, 24, 30, 100],
    normal: "Normal",
    sizes: [
        { id: "Small", to: [7.52, 9.4, 11.28, 13.16, 16.92, 18.8, 22.56, 28.2, 94] },
        { id: "Normal", to: [8, 10, 12, 14, 18, 20, 24, 30, 100] },
        { id: "Medium", to: [8.48, 10.6, 12.72, 14.96, 18.72, 20.72, 24.48, 30, 100] },
        { id: "Large", to: [8.96, 11.2, 13.44, 15.92, 19.44, 21.44, 24.96, 30, 100] },
        { id: "Larger", to: [9.44, 11.8, 14.16, 16.88, 20.16, 22.16, 25.44, 30, 100] },
        { id: "Largest", to: [9.92, 12.4, 14.88, 17.84, 20.88, 22.88, 25.92, 30, 100] },
    ],
};
const textSizePicker = document.getElementById("text-sizes");
// Null for the watch's own, which small Apple Watches have a smaller one of.
let pickedTextSize = new URLSearchParams(location.search).get("textSize");
showWatch();
// The controls beside the watch (simulation.js), which start as the page's address says: ?ambient=true&battery=20. The inspector has
// none, as it doesn't know when its watch is dimmed. Without ?accessibility=... the browser says whether things should move.
const simulation = window.watchiousSimulation;
if (window.matchMedia?.("(prefers-reduced-motion: reduce)").matches) {
    simulation?.show("accessibility", "ReduceMotion");
}
for (const name of simulation?.names ?? []) {
    const value = new URLSearchParams(location.search).get(name);
    if (value !== null) {
        simulation.show(name, value);
    }
}
let isAmbient = false;
let isMotionReduced = false;
showSettings();
const errorView = document.getElementById("error");
const decoder = new TextDecoder();

const root = newNode(0, "#root", document.getElementById("screen"));
// Wear OS goes back with a swipe and has no button for it, so the one for the mouse is beside its screen.
const watchCase = element("div", "watch-case");
watch.append(watchCase);
const nodes = new Map([[0, root]]);
const changedNodes = new Set();
// Since a batch that failed, until the next reset.
let isDamaged = false;
// The browser's until the app says that it has others.
let appLanguage;
// The labels and rings that the watches update by themselves (Label.cs, ProgressView.cs): C# sends their dates once.
const selfUpdatingNodes = new Set();
let isFollowingTime = false;
// Whether the watch lays its pages out from right to left: as the app's language does, until the page's switch says.
let isWatchRightToLeft = false;
window.watchiousPreview = { root, nodes, sendToApp: (message) => socket.send(JSON.stringify(message)) };

// ?route=/detail/7 opens a page as a tapped notification does.
const route = new URLSearchParams(location.search).get("route") ?? "";
// ?language=sk starts the app as on a watch in Slovak.
const language = new URLSearchParams(location.search).get("language") ?? "";
// Relative to the page, whose address has the inspector's token.
const sessionPath = isInspector ? "inspector/page" : `session?platform=${platform}&route=${encodeURIComponent(route)}&languages=${encodeURIComponent(language)}&${settingsInAddress()}&${new URLSearchParams(screenOf(shownWatch))}`;
const sessionUrl = new URL(sessionPath, location.href);
sessionUrl.protocol = location.protocol === "https:" ? "wss:" : "ws:";
const socket = new WebSocket(sessionUrl);
socket.binaryType = "arraybuffer";
socket.onmessage = (message) => {
    if (typeof message.data === "string") {
        receiveText(JSON.parse(message.data));
        return;
    }
    let failure = null;
    try {
        applyPatches(message.data);
    } catch (error) {
        failure = error.message;
    }
    if (isInspector) {
        if (failure !== null) {
            showError(failure);
        }
        return;
    }
    // The app keeps the event handlers this batch replaced until the page confirms it (PreviewSession.cs), and draws the
    // whole screen again after one that failed. The inspector's app is confirmed by its own watch.
    socket.send(JSON.stringify(failure === null ? { applied: true } : { failed: failure }));
};
socket.onclose = () => {
    if (isInspector) {
        showError("The inspector stopped.");
        return;
    }
    // An app that couldn't start has said why.
    const reason = errorView.hidden ? "" : `${errorView.textContent}\n\n`;
    showError(`${reason}The app stopped. This page shows it again once it is started or its code changes.`);
    window.watchiousRunningCode.reloadAfterChange();
};

function showWatch() {
    watch.style.setProperty("--screen-width", `${shownWatch.width}px`);
    watch.style.setProperty("--screen-height", `${shownWatch.height}px`);
    watch.style.setProperty("--screen-corner", `${shownWatch.corner}px`);
    watch.classList.toggle("round", shownWatch.isRound === true);
    ["top", "side", "bottom"].forEach((side, index) => watch.style.setProperty(`--screen-margin-${side}`, `${shownWatch.margins?.[index] ?? 0}px`));
    for (const [name, size] of Object.entries(controlSizes[shownWatch.id] ?? {})) {
        watch.style.setProperty(`--control-${name}`, `${size}px`);
    }
    watchPicker.replaceChildren(...watches.map((candidate) => {
        const option = element("option");
        option.value = candidate.id;
        option.textContent = candidate.name;
        option.selected = candidate === shownWatch;
        return option;
    }));
    showTextSize();
}

function normalTextSize() {
    return textSizes.sizes.find((size) => size.id === (shownWatch.textSize ?? textSizes.normal));
}

function shownTextSize() {
    return textSizes.sizes.find((size) => size.id === pickedTextSize) ?? normalTextSize();
}

function showTextSize() {
    for (let size = 9; size <= 50; size++) {
        watch.style.setProperty(`--text-${size}`, `${textSizeOnWatch(size)}px`);
    }
    watch.style.setProperty("--ring-scale", String(ringScale()));
    // How much larger a text is than by default, by which a row grows.
    watch.style.setProperty("--text-growth", `${Math.max(textSizeOnWatch(17) - normalTextSize().to[textSizes.from.indexOf(17)], 0)}px`);
    textSizePicker.replaceChildren(...textSizes.sizes.map((size) => {
        const option = element("option");
        option.value = size.id;
        option.textContent = `${size.id} text${size === normalTextSize() ? " (default)" : ""}`;
        option.selected = size === shownTextSize();
        return option;
    }));
}

function textSizeOnWatch(size) {
    const { from } = textSizes;
    const { to } = shownTextSize();
    const next = from.findIndex((step) => step >= size);
    if (next <= 0) {
        return size * to.at(next) / from.at(next);
    }
    return to[next - 1] + (to[next] - to[next - 1]) * (size - from[next - 1]) / (from[next] - from[next - 1]);
}

// A FontSize of the app's. In SwiftUI it is right for the watch's default text size, and grows as the lines of the body style do, or
// a large one as the ones of the largest style.
function ownTextSizeOnWatch(size) {
    if (platform === "wearos") {
        return textSizeOnWatch(size);
    }
    const style = textSizes.from.indexOf(size < 24 ? 17 : 40);
    const lineHeight = (textSize) => textSize.to[style] + 2.5;
    return size * lineHeight(shownTextSize()) / lineHeight(normalTextSize());
}

// A ring grows with the text in it. On the 40 mm Apple Watch it is 42 points wide by default, and 63 with the largest text.
function ringScale() {
    return platform === "wearos" ? textSizeOnWatch(16) / 16 : 1 + 1.32 * Math.max(ownTextSizeOnWatch(1) - 1, 0);
}

// What the app's IDeviceDisplay and IDeviceInfo tell, in pixels.
function screenOf(shown) {
    const density = 2;
    return { width: shown.width * density, height: shown.height * density, density, isRound: shown.isRound === true };
}

watchPicker.onchange = () => {
    shownWatch = watches[watchPicker.selectedIndex];
    showWatch();
    keepInAddress("watch", shownWatch.id);
    redrawAtOnce();
    // The app creates its pages again for the other screen, and the page's next patches build them from nothing.
    if (!isInspector && socket.readyState === WebSocket.OPEN) {
        socket.send(JSON.stringify({ screen: screenOf(shownWatch) }));
    }
};

textSizePicker.onchange = () => {
    pickedTextSize = textSizePicker.value;
    showTextSize();
    keepInAddress("textSize", pickedTextSize);
    redrawAtOnce();
};

// The page that is open here, with what the address says about this watch.
if (!isInspector) {
    const allWatches = document.getElementById("all-watches");
    allWatches.onclick = allWatches.onauxclick = () => {
        const address = new URL("watches", location.href);
        address.search = location.search;
        ["watch", "textSize"].forEach((name) => address.searchParams.delete(name));
        const stack = [...nodes.values()].find((node) => node.type === "NavigationStack");
        const page = stack && pages(stack).at(-1);
        address.searchParams.set("route", (page && attribute(page, "Route")) ?? route);
        allWatches.href = address;
    };
}

simulation?.connect((message) => {
    if (socket.readyState === WebSocket.OPEN) {
        socket.send(JSON.stringify(message));
    }
});
simulation?.onChange((name, value) => {
    keepInAddress(name, value);
    showSettings();
    if (name === "ambient" || name === "accessibility") {
        redrawAtOnce();
    }
});

function settingsInAddress() {
    return new URLSearchParams((simulation?.names ?? []).map((name) => [name, simulation.get(name)]));
}

// What the watch itself shows of them. While the app isn't on the screen, the watch shows its face.
function showSettings() {
    isAmbient = simulation?.get("ambient") === "true";
    isMotionReduced = simulation
        ? simulation.get("accessibility").includes("ReduceMotion")
        : window.matchMedia?.("(prefers-reduced-motion: reduce)").matches === true;
    watch.classList.toggle("ambient", isAmbient);
    watch.classList.toggle("without-motion", isMotionReduced);
    watch.classList.toggle("in-background", simulation?.get("app") === "Background");
}

if (simulation) {
    const face = document.getElementById("face");
    const showTime = () => (face.textContent = new Date().toLocaleTimeString([], { hour: "2-digit", minute: "2-digit", hourCycle: "h23" }));
    showTime();
    setInterval(showTime, 1000);
    face.onclick = () => simulation.set("app", "Active");
}

// ?rtl=true turns the watch around in any language.
const directionSwitch = isInspector ? {} : document.getElementById("right-to-left");
directionSwitch.onchange = () => {
    turnWatch(directionSwitch.checked);
    keepInAddress("rtl", isWatchRightToLeft);
    redrawAtOnce();
};
turnWatch(!isInspector && new URLSearchParams(location.search).get("rtl") === "true");

function turnWatch(isRightToLeft) {
    isWatchRightToLeft = isRightToLeft;
    directionSwitch.checked = isRightToLeft;
    root.element.dir = isRightToLeft ? "rtl" : "ltr";
    window.watchiousGlance?.turn(isRightToLeft);
}

function keepInAddress(name, value) {
    const address = new URL(location.href);
    address.searchParams.set(name, value);
    history.replaceState(null, "", address);
}

// What only the page's own switches change doesn't move.
function redrawAtOnce() {
    stopMoves();
    watch.classList.add("still");
    for (const { overflow } of nodes.values()) {
        if (overflow) {
            overflow.leastHeight = Infinity;
        }
    }
    markSubtree(root);
    redraw();
    watch.getBoundingClientRect();
    watch.classList.remove("still");
}

// The languages of the app's texts. A watch starts the app again in its new language.
function showLanguages(languages, current) {
    const picker = document.getElementById("languages");
    const shown = languages.find((candidate) => current === candidate || current.startsWith(`${candidate}-`)) ?? languages[0];
    picker.hidden = false;
    picker.replaceChildren(...languages.map((candidate) => {
        const option = element("option");
        option.value = candidate;
        option.textContent = new Intl.DisplayNames([candidate], { type: "language" }).of(candidate);
        option.selected = candidate === shown;
        return option;
    }));
    picker.onchange = () => {
        const address = new URL(location.href);
        address.searchParams.set("language", picker.value);
        address.searchParams.delete("rtl");
        location.href = address;
    };
}

// Errors from the app, its languages and their direction; and for the inspector, the events the watch dispatched, the app's log, what its
// complications and cards show, and its connection status.
function receiveText(message) {
    if (simulation?.receive(message)) {
        return;
    }
    if (message.error) {
        showError(message.error);
        hooks.onError?.(message.error);
    } else if (message.languages) {
        appLanguage = message.language;
        showLanguages(message.languages, message.language);
    } else if (message.isRightToLeft) {
        if (isInspector || !new URLSearchParams(location.search).has("rtl")) {
            turnWatch(true);
        }
    } else if (message.status) {
        if (message.status === "reset") {
            reset();
            isDamaged = false;
        }
        hooks.onStatus?.(message.status);
    } else if (message.name) {
        hooks.onEvent?.(message);
    } else if (message.log) {
        hooks.onLog?.(message.log);
    } else if (message.complication || message.card) {
        hooks.onGlance?.(message);
    }
}

// The next patches build the tree from nothing: the watch app started again, or sends its whole tree after a failure.
function reset() {
    changedNodes.clear();
    nodes.clear();
    nodes.set(0, root);
    root.children = [];
    root.element.replaceChildren();
    watchCase.replaceChildren();
    errorView.hidden = true;
}

document.addEventListener("keydown", (keyEvent) => {
    if (keyEvent.key === "Escape") {
        const stack = [...nodes.values()].find((node) => node.type === "NavigationStack");
        if (stack) {
            closeDialogOrGoBack(stack);
        }
    }
});

// The finger on the watch, and the controls under it that listen to taps, long presses or swipes (View.cs), the innermost one first.
let touch = null;
const gestures = ["tapped", "longpressed", "swiped"];
const LongPressTime = 500;
const TouchSlop = 8;
const SwipeLength = 24;
const SwipeItemWidth = 56;
const PullLength = 68;

watch.addEventListener("pointerdown", (event) => {
    const listeners = [...nodes.values()]
        .filter((node) => gestures.some((name) => node.events.has(name)) && node.element.contains(event.target) && isEnabled(node))
        .sort((one, other) => one.element.contains(other.element) ? 1 : -1);
    clearTimeout(touch?.timer);
    const swipeView = swipeViewAt(event.target);
    if (swipedRow && swipedRow !== swipeView) {
        coverRow();
    }
    touchWithCrown(event.target);
    touch = {
        x: event.clientX, y: event.clientY, listeners, hasMoved: false, isUsed: false, timer: null, swipeView, rowStart: swipeView?.element.pulled ?? 0, isPulling: false,
        scrollView: horizontalViewAt(event.target), isScrolling: false, list: refreshableListAt(event.target), isRefreshing: false,
    };
    const held = listenerTo("longpressed");
    if (held) {
        touch.timer = setTimeout(() => use(held, "longpressed"), LongPressTime);
    }
});

window.addEventListener("pointermove", (event) => {
    if (!touch || touch.isUsed) {
        return;
    }
    const [x, y] = [event.clientX - touch.x, event.clientY - touch.y];
    if (!touch.hasMoved && Math.hypot(x, y) > TouchSlop) {
        touch.hasMoved = true;
        clearTimeout(touch.timer);
        const isSideways = Math.abs(x) > Math.abs(y);
        const isPull = touch.swipeView !== null && isSideways && (touch.rowStart !== 0 || swipeItemsAt(touch.swipeView, x).length > 0);
        // The browser scrolls with a finger by itself.
        touch.isScrolling = touch.scrollView !== null && isSideways && event.pointerType !== "touch"
            && (canScrollSideways(touch.scrollView, x) || (!isPull && !isPagesOwnSwipe(touch.scrollView, x > 0 ? "Right" : "Left")));
        touch.scrollStart = touch.isScrolling ? touch.scrollView.element.scrolled.scrollLeft + x : 0;
        touch.isPulling = isPull && !touch.isScrolling;
        touch.isRefreshing = touch.list !== null && !isSideways && y > 0 && event.pointerType !== "touch";
    }
    if (touch.isRefreshing) {
        touch.list.pulled = Math.max(y, 0) / PullLength;
        if (platform === "watchos" && touch.list.pulled >= 1) {
            // It doesn't wait for the finger to leave the screen.
            touch.isRefreshing = false;
            touch.isUsed = true;
            releaseList(touch.list);
        } else {
            moveRefreshIndicator(touch.list);
        }
    }
    if (touch.isScrolling) {
        touch.scrollView.element.scrolled.scrollLeft = touch.scrollStart - x;
    }
    if (touch.isPulling) {
        const pulled = touch.rowStart + x;
        pullRow(touch.swipeView, swipeItemsAt(touch.swipeView, pulled).length > 0 ? pulled : 0);
    }
});

window.addEventListener("pointerup", (event) => {
    if (!touch) {
        return;
    }
    clearTimeout(touch.timer);
    if (touch.isScrolling) {
        touch.isScrolling = false;
        touch.isUsed = true;
        return;
    }
    if (touch.isRefreshing) {
        touch.isRefreshing = false;
        touch.isUsed = true;
        releaseList(touch.list);
        return;
    }
    if (touch.isPulling) {
        touch.isPulling = false;
        touch.isUsed = true;
        settleRow(touch.swipeView);
        return;
    }
    if (touch.rowStart !== 0) {
        touch.isUsed = !event.target.closest(".swipe-items");
        coverRow();
        return;
    }
    const [x, y] = [event.clientX - touch.x, event.clientY - touch.y];
    const swiped = listenerTo("swiped");
    if (!swiped || touch.isUsed || Math.max(Math.abs(x), Math.abs(y)) < SwipeLength) {
        return;
    }
    const direction = Math.abs(x) > Math.abs(y) ? (x > 0 ? "Right" : "Left") : (y > 0 ? "Down" : "Up");
    if (!isPagesOwnSwipe(swiped, direction)) {
        use(swiped, "swiped", direction);
    }
});

// A swipe or long press on a Button is no click.
watch.addEventListener("click", (event) => {
    if (touch?.isUsed) {
        touch.isUsed = false;
        event.stopPropagation();
        event.preventDefault();
    }
}, true);

watch.addEventListener("click", (event) => {
    const tapped = touch && listenerTo("tapped");
    const control = event.target.closest(clickableControls);
    if (tapped && !touch.hasMoved && !(control && tapped.element.contains(control)) && event.detail % tapped.requiredTaps === 0) {
        send(tapped, "tapped");
    }
});

// A Card is only one with an OnClick.
const clickableControls = "button, input, select, label, .card.clickable";

// The browser would take a picture along.
watch.addEventListener("dragstart", (event) => event.preventDefault());

function listenerTo(name) {
    return touch.listeners.find((node) => node.events.has(name));
}

function use(node, name, value) {
    touch.isUsed = true;
    send(node, name, value);
}

// The innermost ScrollView with a horizontal Orientation around what the mouse is on.
function horizontalViewAt(target) {
    return [...nodes.values()]
        .filter((node) => node.type === "HorizontalScrollView" && node.element.contains(target))
        .sort((one, other) => one.element.contains(other.element) ? 1 : -1)[0] ?? null;
}

// Whether there is more of it where a finger that goes this way takes it from.
function canScrollSideways(view, distance) {
    const { offset, shown, length } = scrollOf(view);
    return distance > 0 === isRightToLeft(view) ? offset + shown < length - 1 : offset > 0;
}

// The List with a Refreshing (List.cs) around what the mouse is on, when a pull down has it load its rows again.
function refreshableListAt(target) {
    const list = [...nodes.values()].find((node) => node.type === "List" && node.events.has("refreshing") && node.element.contains(target));
    return list && list.element.scrollTop <= 0 && isEnabled(list) && !isRefreshing(list) && !target.closest(".list.placeholder") ? list : null;
}

function releaseList(list) {
    if (list.pulled >= 1) {
        list.refreshesBefore = refreshes(list);
        send(list, "refreshing");
    }
    list.pulled = 0;
    moveRefreshIndicator(list);
}

function moveRefreshIndicator(list) {
    const indicators = refreshIndicators(list);
    if (indicators.length === 0) {
        list.indicator?.remove();
    } else if (list.indicator.parentElement !== list.element) {
        list.element.prepend(list.indicator);
    }
}

// How many times C# has loaded the rows again. It has done so once more when it sends another number.
function refreshes(list) {
    return attribute(list, "Refreshes") ?? "0";
}

function isRefreshing(list) {
    return attribute(list, "IsRefreshing") === "true" || list.refreshesBefore === refreshes(list);
}

function refreshIndicators(list) {
    const share = isRefreshing(list) ? 1 : list.pulled ?? 0;
    if (share === 0) {
        return [];
    }
    if (!list.indicator) {
        list.indicator = element("div", "refresh-indicator");
        list.ring = element("div", "ring");
        list.spinner = element("div", "spinner");
    }
    // Beyond the end of the way it follows the mouse more and more slowly.
    list.indicator.style.setProperty("--place", share <= 1 ? share : 2 - 1 / share);
    list.indicator.style.setProperty("--fraction", Math.min(share, 1));
    setChildren(list.indicator, [isRefreshing(list) ? list.spinner : list.ring]);
    return [list.indicator];
}

// The SwipeView (SwipeView.cs) whose row has been pulled to the side, and shows its actions there.
let swipedRow = null;

function swipeViewAt(target) {
    const view = [...nodes.values()].find((node) => node.type === "SwipeView" && node.element.row?.contains(target));
    return view && isEnabled(view) && !target.closest(".placeholder") ? view : null;
}

// The ones of a row that is pulled to the left are at its right side. On Wear OS that is their side in every language.
function swipeItemsAt(view, pulled) {
    const isAtEnd = pulled < 0 !== (platform === "watchos" && isRightToLeft(view));
    return isAtEnd ? view.element.itemsAtEnd : view.element.itemsAtStart;
}

function pullRow(view, pulled, isAnimated = false) {
    const { row } = view.element;
    view.element.pulled = pulled;
    row.style.transition = isAnimated ? "transform 0.25s" : "";
    row.style.transform = pulled === 0 ? "" : `translateX(${pulled}px)`;
    if (pulled !== 0) {
        row.dataset.swiped = swipeItemsAt(view, pulled) === view.element.itemsAtEnd ? "end" : "start";
        row.style.setProperty("--pulled", `${Math.abs(pulled)}px`);
        row.dataset.isSwipedAcross = String(isPulledAcross(view));
        swipedRow = view;
    } else {
        delete row.dataset.swiped;
    }
}

// A swipe this far runs the first action, but not on an Apple Watch.
function isPulledAcross(view) {
    return platform === "wearos" && Math.abs(view.element.pulled) > view.element.row.offsetWidth * 0.6;
}

function settleRow(view) {
    const { pulled } = view.element;
    const items = swipeItemsAt(view, pulled);
    const width = items.length * SwipeItemWidth;
    if (isPulledAcross(view)) {
        send(items[0], "click");
        coverRow();
    } else if (Math.abs(pulled) > width / 2) {
        pullRow(view, Math.sign(pulled) * width, true);
    } else {
        coverRow();
    }
}

function coverRow() {
    if (swipedRow) {
        pullRow(swipedRow, 0, true);
        swipedRow = null;
    }
}

// Of a List's row in a SwipeView: the actions beside it, the first of them at the edge of the screen. Wear OS goes back on a swipe to the
// right, so it has the actions of both sides at the right side, and place for two.
function swipeItemsBeside(row) {
    const view = row.type === "SwipeView" ? row : row.parent;
    if (view?.type !== "SwipeView") {
        return [];
    }
    const itemsOf = (side) => view.children.filter((child) => child.type === side).flatMap((child) => child.children).filter(isVisible);
    const target = view.element;
    target.itemsAtEnd = platform === "wearos" ? [...itemsOf("RightItems"), ...itemsOf("LeftItems")].slice(0, 2) : itemsOf("RightItems");
    target.itemsAtStart = platform === "wearos" ? [] : itemsOf("LeftItems");
    setChildren(target.atEnd, target.itemsAtEnd.map((item) => item.element));
    setChildren(target.atStart, target.itemsAtStart.map((item) => item.element));
    return [target.atEnd, target.atStart];
}

// The mouse wheel does these here: it scrolls and turns tabs. And Wear OS goes back on a swipe to the right.
function isPagesOwnSwipe(node, direction) {
    const isVertical = direction === "Up" || direction === "Down";
    for (let around = node.parent; around; around = around.parent) {
        if (around.type === "ScrollView" || around.type === "List" ? isVertical : around.type === "HorizontalScrollView" && !isVertical) {
            return true;
        }
        if (around.type === "TabView" && isVertical === (attribute(around, "Style") !== "HorizontalPage")) {
            return true;
        }
        if (around.type === "Page") {
            return platform === "wearos" && direction === "Right" && isBackEnabled(around);
        }
    }
    return false;
}

// A dialog closes first, as on the watch.
function closeDialogOrGoBack(stack) {
    const dialog = openDialog(stack);
    if (dialog) {
        send(dialog, "dismissed");
    } else {
        goBack(stack);
    }
}

// The watch's own way back. A page that decides itself (IPage.HandlesBack) is asked.
function goBack(stack) {
    const stackPages = pages(stack);
    const page = stackPages.at(-1);
    if (stackPages.length < 2 || !isBackEnabled(page)) {
        return;
    }
    if (page.events.has("backpressed")) {
        send(page, "backpressed");
    } else {
        send(stack, "back", String(stackPages.length - 1));
    }
}

function isBackEnabled(page) {
    return attribute(page, "IsBackEnabled") !== "false";
}

function showError(message) {
    errorView.textContent = message;
    errorView.hidden = false;
}

function send(node, name, value) {
    const id = node.events.get(name);
    if (id === undefined || socket.readyState !== WebSocket.OPEN) {
        return;
    }
    socket.send(JSON.stringify({ id, name, value: value ?? null }));
}

function newNode(id, type, element) {
    return { id, type, element, attributes: new Map(), events: new Map(), children: [], text: null, parent: null };
}

function find(id) {
    const node = nodes.get(id);
    if (!node) {
        throw new Error(`Watchious patches refer to unknown node ${id}.`);
    }
    return node;
}

function checkIndex(index, count) {
    if (index < 0 || index >= count) {
        throw new Error(`Watchious patches refer to child ${index} of ${count}.`);
    }
}

function applyPatches(buffer) {
    const view = new DataView(buffer);
    let position = 0;
    const int32 = () => {
        const value = view.getInt32(position, true);
        position += 4;
        return value;
    };
    const uint32 = () => {
        const value = view.getUint32(position, true);
        position += 4;
        return value;
    };
    const uint64 = () => {
        const value = view.getBigUint64(position, true);
        position += 8;
        return Number(value);
    };
    const string = () => {
        const length = int32();
        if (length < 0) {
            return null;
        }
        const value = decoder.decode(new Uint8Array(buffer, position, length));
        position += length;
        return value;
    };

    const operations = isInspector ? [] : null;
    const version = int32();
    const wasDamaged = isDamaged;
    isDamaged = true;
    if (version !== 3) {
        throw new Error(`This page supports Watchious patch protocol 3, not ${version}.`);
    }
    if (wasDamaged && !(position < buffer.byteLength && view.getUint8(position) === 11)) {
        throw new Error("An earlier batch of Watchious patches failed, and the tree wasn't reset since.");
    }

    while (position < buffer.byteLength) {
        const operation = view.getUint8(position++);
        const id = uint32();
        switch (operation) {
            case 1: {
                const node = create(id, string());
                operations?.push(`create ${node.type} #${id}`);
                break;
            }
            case 2: {
                const node = create(id, "#text");
                node.text = string();
                operations?.push(`create text #${id} ${JSON.stringify(node.text)}`);
                break;
            }
            case 3: {
                const node = find(id);
                const name = string();
                const value = string();
                if (value === null) {
                    node.attributes.delete(name);
                } else {
                    node.attributes.set(name, value);
                }
                operations?.push(`#${id} ${name} = ${JSON.stringify(value)}`);
                markChanged(node);
                markOthersOf(node, name);
                break;
            }
            case 4: {
                const node = find(id);
                const name = string();
                node.attributes.delete(name);
                operations?.push(`#${id} remove ${name}`);
                markChanged(node);
                markOthersOf(node, name);
                break;
            }
            case 5: {
                const node = find(id);
                const name = string();
                const handler = uint64();
                node.events.set(name, handler);
                operations?.push(`#${id} on ${name} -> handler ${handler}`);
                break;
            }
            case 6: {
                const name = string();
                find(id).events.delete(name);
                operations?.push(`#${id} remove on ${name}`);
                break;
            }
            case 7: {
                const node = find(id);
                node.text = string();
                operations?.push(`#${id} text = ${JSON.stringify(node.text)}`);
                markChanged(node);
                break;
            }
            case 8: {
                const parent = find(id);
                const index = int32();
                const child = find(uint32());
                checkIndex(index, parent.children.length + 1);
                parent.children.splice(index, 0, child);
                child.parent = parent;
                operations?.push(`insert #${child.id} into #${id} at ${index}`);
                markChanged(parent);
                // Its place depends on the parent it now has.
                markChanged(child);
                break;
            }
            case 9: {
                const parent = find(id);
                const index = int32();
                checkIndex(index, parent.children.length);
                const [child] = parent.children.splice(index, 1);
                forget(child);
                operations?.push(`remove #${child.id} from #${id} at ${index}`);
                markChanged(parent);
                break;
            }
            case 10: {
                const parent = find(id);
                const fromIndex = int32();
                const toIndex = int32();
                checkIndex(fromIndex, parent.children.length);
                checkIndex(toIndex, parent.children.length);
                const [child] = parent.children.splice(fromIndex, 1);
                parent.children.splice(toIndex, 0, child);
                operations?.push(`move #${child.id} in #${id} from ${fromIndex} to ${toIndex}`);
                markChanged(parent);
                break;
            }
            case 11:
                reset();
                operations?.push("reset");
                break;
            default:
                throw new Error(`Unknown Watchious patch operation ${operation}.`);
        }
    }

    redraw();
    isDamaged = false;
    hooks.onBatch?.(buffer.byteLength, operations);
}

function spacing(node, name, defaultValue) {
    const value = attribute(node, name);
    return value === null ? defaultValue : `${Number(value)}px`;
}

function redraw() {
    const showMoves = startMoves();
    changedNodes.forEach(render);
    // After all of them have their place: a List's row can have its control's background. And a Spacer makes the stacks around it as
    // high as they can be, and what is beside it narrower.
    const hasSpacer = [...nodes.values()].some((node) => node.type === "Spacer");
    for (const node of hasSpacer ? nodes.values() : changedNodes) {
        placeByOptions(node);
        applyViewProperties(node);
    }
    if (platform === "watchos") {
        [...nodes.values()].forEach(spaceOut);
    }
    changedNodes.clear();
    [...nodes.values()].filter((node) => node.type === "Page").forEach(showAroundPage);
    fitPage();
    [...nodes.values()].filter((node) => node.type === "Shape").forEach(drawShape);
    [...nodes.values()].filter((node) => node.type === "Chart").forEach(drawChart);
    [...nodes.values()].filter((node) => node.element?.showNativeView).forEach(drawNativeView);
    showMoves();
}

function create(id, type) {
    if (nodes.has(id)) {
        throw new Error(`Watchious node ${id} was created twice.`);
    }
    const node = newNode(id, type, null);
    node.element = createElement(node);
    nodes.set(id, node);
    markChanged(node);
    return node;
}

// A Label shows the text inside it, so a change to that text redraws the Label. And a List shows what is in its sections, in a Virtualize
// and in a SwipeView, and a Grid what is in its rows.
function markChanged(node) {
    changedNodes.add(node);
    if ((node.type === "#text" || node.type === "GridRow" || sectionTypes.has(node.type) || virtualTypes.has(node.type) || swipeTypes.has(node.type)) && node.parent) {
        markChanged(node.parent);
    }
}

// A control's options and whether it is visible decide its parent's layout too: a page's slots, a stack's width. The
// controls in a disabled one are disabled. And any control can have a color of the theme.
function markOthersOf(node, name) {
    if ((name === "HorizontalOptions" || name === "VerticalOptions" || name === "IsVisible" || name === "FillsScreen") && node.parent) {
        markChanged(node.parent);
    }
    if (name === "IsVisible" && containsScrolling(node)) {
        for (let parent = node.parent; parent; parent = parent.parent) {
            changedNodes.add(parent);
        }
    }
    if (name === "IsEnabled" || name === "FlowDirection" || node.type === "NavigationStack") {
        markSubtree(node);
    }
}

function markSubtree(node) {
    changedNodes.add(node);
    node.children.forEach(markSubtree);
}

function forget(node) {
    nodes.delete(node.id);
    node.children.forEach(forget);
}

function element(tag, className) {
    const created = document.createElement(tag);
    if (className) {
        created.className = className;
    }
    return created;
}

function createElement(node) {
    switch (node.type) {
        case "#text":
            return document.createTextNode("");
        case "NavigationStack": {
            const stack = element("div", "navigation-stack");
            const back = element("button", "back-button");
            back.onclick = () => closeDialogOrGoBack(node);
            stack.back = back;
            return stack;
        }
        case "Page":
        case "Tab": {
            const page = element("div", node.type === "Tab" ? "page tab" : "page");
            page.topBar = newNode(-1, toolbarType, element("div", "toolbar top"));
            page.bottomBar = newNode(-2, toolbarType, element("div", "toolbar bottom"));
            page.titleRow = newNode(-3, "SectionHeader", element("div", "page-title section-header"));
            page.titleRow.element.setAttribute("role", "heading");
            return page;
        }
        case "Dialog": {
            const dialog = element("div", "dialog");
            dialog.setAttribute("role", "alertdialog");
            dialog.heading = element("div", "dialog-title");
            dialog.message = element("div", "dialog-message");
            dialog.buttons = element("div", "dialog-buttons");
            dialog.icon = element("div", "confirmation-icon");
            dialog.curvedText = element("div", "curved-text");
            dialog.close = element("button", "dialog-close");
            dialog.close.textContent = "✕";
            dialog.close.onclick = () => send(node, "dismissed");
            return dialog;
        }
        case "Notification":
            return element("div", "notification-view");
        case "TabView": {
            const view = element("div", "tab-view");
            view.dots = element("div", "tab-dots");
            view.shownIndex = 0;
            view.onwheel = (event) => turnTabsWithWheel(node, event);
            return view;
        }
        case "ScrollView":
            return scrollingElement(node, "scroll-view");
        case "HorizontalScrollView": {
            // A box in the control's place, and in it what scrolls, which goes on up to the screen's edges.
            const view = element("div", "horizontal-scroll");
            view.scrolled = scrollingElement(node, "hstack");
            view.append(view.scrolled);
            return view;
        }
        case "List": {
            const list = scrollingElement(node, "list");
            list.onscroll = () => {
                noteEnd(node);
                if (!touch?.isPulling) {
                    coverRow();
                }
                straightenRows(node);
                followVirtualRows(node);
                bendRows(node);
            };
            return list;
        }
        case "Virtualize": {
            const rows = element("div", "vstack");
            rows.missingAbove = newNode(-5, "MissingRows", element("div", "missing-rows"));
            rows.missingBelow = newNode(-6, "MissingRows", element("div", "missing-rows"));
            return rows;
        }
        case "VirtualizeItem":
            return element("div", "vstack");
        case "SwipeView": {
            const view = element("div", "vstack");
            view.atEnd = element("div", "swipe-items at-end");
            view.atStart = element("div", "swipe-items at-start");
            view.pulled = 0;
            return view;
        }
        case "SwipeItem": {
            const button = element("button", "swipe-item");
            button.onclick = () => send(node, "click");
            return button;
        }
        case "LeftItems":
        case "RightItems":
            // The SwipeView shows what is in them (swipeItemsBeside).
            return element("span");
        case "VStack":
            return element("div", "vstack");
        case "HStack":
        case "GridRow":
            return element("div", "hstack");
        case "PickerGroup":
            return element("div", "picker-group");
        case "ZStack":
            return element("div", "zstack");
        case "Grid":
            return element("div", "grid");
        case "Spacer":
            return element("div", "spacer");
        case "ViewThatFits":
            return element("div", "view-that-fits");
        case "Section":
            return element("div", "vstack section");
        case "SectionHeader": {
            const header = element("div", "section-header");
            header.setAttribute("role", "heading");
            return header;
        }
        case "SectionFooter":
            return element("div", "section-footer");
        case "LabeledContent": {
            const row = element("div", "labeled-content");
            row.text = element("span", "text");
            row.setting = element("span", "value");
            return row;
        }
        case "NavigationLink": {
            const link = element("button", "button navigation-link");
            link.text = element("span", "text");
            link.setting = element("span", "value");
            link.texts = element("span", "texts");
            const chevron = element("span", "chevron");
            chevron.textContent = "›";
            link.append(link.texts, chevron);
            link.onclick = () => send(node, "click");
            return link;
        }
        case "Card":
            return createCard(node);
        case "Label":
            return element("div", "label");
        case "Button": {
            const button = element("button", "button");
            button.text = element("span", "text");
            button.secondaryText = element("span", "secondary-text");
            button.texts = element("span", "texts");
            button.onclick = () => send(node, "click");
            return button;
        }
        case "IconButton": {
            const button = element("button", "icon-button");
            button.onclick = () => send(node, "click");
            return button;
        }
        case "CheckBox":
        case "RadioButton": {
            const choice = element("label", "toggle choice");
            choice.text = element("span");
            choice.input = element("input");
            choice.input.type = node.type === "CheckBox" ? "checkbox" : "radio";
            // The page decides, as with a Toggle.
            choice.input.onchange = () => {
                send(node, "toggled", choice.input.checked ? "true" : "false");
                choice.input.checked = attribute(node, "IsChecked") === "true";
            };
            choice.text.onclick = (event) => {
                if (node.events.has("click")) {
                    event.preventDefault();
                    send(node, "click");
                }
            };
            const mark = element("span", "mark");
            mark.append(choice.input);
            choice.append(choice.text, mark);
            return choice;
        }
        case "Toggle": {
            const toggle = element("label", "toggle");
            toggle.text = element("span");
            toggle.input = element("input");
            toggle.input.type = "checkbox";
            // The page decides, as on the watches: the checkbox shows IsOn, which a page that refuses the change keeps.
            toggle.input.onchange = () => {
                send(node, "toggled", toggle.input.checked ? "true" : "false");
                toggle.input.checked = attribute(node, "IsOn") === "true";
            };
            toggle.append(toggle.text, toggle.input);
            return toggle;
        }
        case "ProgressView":
            return element("div", "progress-view");
        case "Picker": {
            const picker = element("label", "picker");
            picker.text = element("span");
            picker.setting = element("span", "value");
            picker.texts = element("span", "texts");
            picker.select = element("select");
            picker.select.onchange = () => sendSelected(node, picker.select.selectedIndex);
            return picker;
        }
        case "DatePicker":
        case "TimePicker": {
            const picker = element("label", "picker button as-row");
            picker.text = element("span");
            picker.setting = element("span", "value");
            picker.texts = element("span", "texts");
            picker.input = element("input");
            picker.input.type = node.type === "DatePicker" ? "date" : "time";
            // A click on its text would only mark the day or the hour.
            picker.input.onclick = () => picker.input.showPicker();
            picker.input.onchange = () => {
                const value = picker.input.value;
                // Empty once the user clears it, which a watch can't.
                if (value !== "") {
                    send(node, "selected", /^\d\d:\d\d$/.test(value) ? `${value}:00` : value);
                }
                renderDateOrTime(node);
            };
            picker.append(picker.texts, picker.input);
            return picker;
        }
        case "DurationPicker": {
            const picker = element("div", "picker button as-row duration-picker");
            picker.text = element("span");
            picker.setting = element("span", "value");
            picker.texts = element("span", "texts");
            picker.parts = durationParts.map(({ unit, seconds, count }) => {
                const part = element("select");
                part.seconds = seconds;
                part.count = count;
                part.unit = unit;
                part.append(...Array.from({ length: count }, (_, amount) => {
                    const option = element("option");
                    option.textContent = unitText(unit, amount, "short");
                    return option;
                }));
                part.onchange = () => sendSelected(node, picker.parts.reduce((sum, { selectedIndex, seconds }) => sum + selectedIndex * seconds, 0));
                return part;
            });
            picker.append(picker.texts);
            return picker;
        }
        case "TextField":
        case "Editor": {
            const isEditor = node.type === "Editor";
            const input = element(isEditor ? "textarea" : "input", isEditor ? "text-field editor" : "text-field");
            input.oninput = () => {
                send(node, "changed", input.value);
                restThen(input, () => showText(node));
            };
            // "Done". In an Editor Enter is a new line.
            input.onkeydown = (event) => {
                if (event.key === "Enter" && !event.isComposing && (!isEditor || event.ctrlKey)) {
                    send(node, "completed");
                }
            };
            return input;
        }
        case "Image":
            return element("span", "image");
        case "Gauge":
            return element("div", "gauge");
        case "ToolbarItem": {
            // Its place in the markup, which stays empty: the page shows its button (showAroundContent).
            const place = element("span");
            place.hidden = true;
            place.button = element("button");
            place.button.onclick = () => send(node, "click");
            return place;
        }
        case "Wear.TimeText":
            return element("div", "time-text");
        case "Wear.CurvedText":
            return element("div", "curved-text");
        case "DigitalCrownRotation":
            return withSteps(node, element("div", "vstack crown-rotation"));
        case "Slider": {
            const slider = withSteps(node, element("div", "slider"));
            slider.bar = element("div", "slider-bar");
            slider.append(slider.less, slider.bar, slider.more);
            return slider;
        }
        case "Stepper": {
            const stepper = withSteps(node, element("div", "stepper"));
            stepper.content = element("div", "stepper-content");
            stepper.append(stepper.less, stepper.content, stepper.more, element("div", "stepper-level"));
            return stepper;
        }
        case "Shape": {
            const shape = element("div", "shape");
            shape.picture = document.createElementNS("http://www.w3.org/2000/svg", "svg");
            shape.append(shape.picture);
            return shape;
        }
        case "GraphicsView": {
            const drawing = element("div", "drawing");
            drawing.picture = document.createElementNS("http://www.w3.org/2000/svg", "svg");
            drawing.append(drawing.picture);
            return drawing;
        }
        case "Chart": {
            const chart = element("div", "chart");
            chart.picture = document.createElementNS("http://www.w3.org/2000/svg", "svg");
            chart.append(chart.picture);
            return chart;
        }
        // SwiftUI and Compose draw it on the watch, so here is only its place, unless it is one of Watchious's own (map.js).
        case "NativeView":
            return element("div", "native-view");
        case "NativePart":
            return element("span");
        // A sketch: the watch's own view shows what the watch or the iPhone plays.
        case "Apple.NowPlayingView": {
            const view = element("div", "now-playing");
            const title = element("div");
            title.textContent = "Now Playing";
            const buttons = element("div", "now-playing-buttons");
            buttons.append(...["SkipPrevious", "Pause", "SkipNext"].map((materialIcon) => window.watchiousIcons.glyph("wearos", { materialIcon })));
            view.append(title, buttons);
            return view;
        }
        default: {
            // A control this page has no element for (https://github.com/Kebechet/Watchious/issues/3): shown as a
            // warning, with its children, instead of dropped.
            console.warn(`Watchious: unknown control ${node.type}`);
            const unknown = element("div", "vstack unknown");
            unknown.dataset.type = node.type;
            return unknown;
        }
    }
}

// The names that a control has for its range and its step.
const rangeNames = {
    DigitalCrownRotation: ["From", "Through", "By"],
    Slider: ["Minimum", "Maximum", "Step"],
    Stepper: ["Minimum", "Maximum", "Increment"],
};
const restMilliseconds = 500;

// As on the watches: while the user types or turns, C#'s answers to earlier changes arrive after newer ones, so the control keeps its own
// value (as long as it has a rest). After a 0.5 s rest the page decides, which can change or refuse it.
function restThen(target, show) {
    clearTimeout(target.rest);
    target.rest = setTimeout(() => {
        target.rest = undefined;
        show();
    }, restMilliseconds);
}

function sendSelected(node, value) {
    send(node, "selected", String(value));
    restThen(node.element, () => render(node));
}

function rangeOf(node) {
    const [minimumName, maximumName, stepName] = rangeNames[node.type];
    const minimum = Number(attribute(node, minimumName) ?? 0);
    const maximum = Math.max(Number(attribute(node, maximumName) ?? minimum), minimum);
    const step = Number(attribute(node, stepName) ?? 1) || 1;
    // The last step is a smaller one if they don't end at the maximum.
    return { minimum, maximum, step, count: Math.ceil((maximum - minimum) / step - 1e-9) };
}

// The controls that the crown turns (FocusableView.cs), in the hosts' way: each page or tab has one that the mouse wheel turns in the crown's
// place, wherever the mouse is. It is the one clicked last or that C# gave the focus, and where nothing scrolls the first one from the start.
// Undefined means that nothing had it yet, and null that the page has it. Without one the wheel turns the control under the mouse.
const focusableTypes = new Set(["DigitalCrownRotation", "Slider", "Stepper", "Picker"]);

function takesCrown(node) {
    return focusableTypes.has(node.type) && !isPickerRow(node) && isEnabled(node);
}

function crownOf(screen) {
    const control = screen?.element.crown;
    return control && nodes.get(control.id) !== control ? undefined : control;
}

function giveCrown(screen, control) {
    const before = crownOf(screen);
    screen.element.crown = control;
    for (const changed of new Set([before, control])) {
        if (changed && changed.element.knownFocus !== (changed === control)) {
            changed.element.knownFocus = changed === control;
            send(changed, "focuschanged", String(changed === control));
        }
    }
}

function touchWithCrown(target) {
    const screen = shownScreen();
    if (!screen?.element.contains(target)) {
        return;
    }
    const touched = [...descendants(screen)].filter((node) => node.element.contains(target));
    const control = touched.find(takesCrown);
    if (control) {
        giveCrown(screen, control);
    } else if (hasVerticalTabs(screen) || touched.some((node) => node.type === "List" || node.type === "ScrollView")) {
        giveCrown(screen, null);
    }
}

function hasVerticalTabs(screen) {
    return screen.type === "Tab" && attribute(screen.parent, "Style") !== "HorizontalPage";
}

// Only a change of IsFocused moves the crown, and not the answer to an event.
function followFocus(screen) {
    const controls = [...descendants(screen)].filter((node) => takesCrown(node) && isShown(node));
    for (const control of controls) {
        const isWanted = attribute(control, "IsFocused") === "true";
        if (isWanted !== (control.element.knownFocus ?? false)) {
            control.element.knownFocus = isWanted;
            if (isWanted) {
                giveCrown(screen, control);
            } else if (crownOf(screen) === control) {
                giveCrown(screen, null);
            }
        }
    }
    if (crownOf(screen) === undefined && controls.length > 0 && !scrolls(screen) && !hasVerticalTabs(screen)) {
        giveCrown(screen, controls[0]);
    }
}

watch.addEventListener("wheel", (event) => {
    const screen = shownScreen();
    const control = crownOf(screen);
    if (control && screen.element.contains(event.target)) {
        event.stopPropagation();
        turnControl(control, event);
    }
}, { capture: true, passive: false });

const turnsPerStep = { Low: 6, Medium: 2, High: 1 };

function turnControl(node, event) {
    if (!isEnabled(node)) {
        return;
    }
    event.preventDefault();
    // One notch is one step, whether the browser reports it as about 100 pixels or as 3 lines.
    const notches = event.deltaMode === WheelEvent.DOM_DELTA_PIXEL ? event.deltaY / 100
        : event.deltaMode === WheelEvent.DOM_DELTA_LINE ? event.deltaY / 3
        : event.deltaY;
    const target = node.element;
    target.partialStep = (target.partialStep ?? 0) + notches / turnsPerStep[attribute(node, "Sensitivity") ?? "High"];
    const steps = Math.trunc(target.partialStep);
    target.partialStep -= steps;
    if (node.type === "Picker") {
        const index = Math.min(Math.max(target.select.selectedIndex + steps, 0), target.select.options.length - 1);
        if (index !== target.select.selectedIndex) {
            target.select.selectedIndex = index;
            sendSelected(node, index);
        }
    } else {
        changeValue(node, target, steps);
    }
}

// The buttons, the arrow keys and the mouse wheel, which stands in for the crown, change its value: down turns it up, as the crown
// scrolls a list down.
function withSteps(node, target) {
    target.tabIndex = 0;
    target.less = stepButton(node, target, "less", "Decrease", -1);
    target.more = stepButton(node, target, "more", "Increase", 1);
    target.onwheel = (event) => turnControl(node, event);
    target.onkeydown = (event) => {
        const toRight = isRightToLeft(node) ? -1 : 1;
        const steps = { ArrowUp: 1, ArrowRight: toRight, ArrowDown: -1, ArrowLeft: -toRight }[event.key];
        if (steps && event.target === target && isEnabled(node)) {
            event.preventDefault();
            changeValue(node, target, steps);
        }
    };
    return target;
}

function stepButton(node, target, className, name, steps) {
    const button = element("button", `step-button ${className}`);
    button.setAttribute("aria-label", name);
    button.onclick = () => changeValue(node, target, steps);
    return button;
}

// Its own value while it changes, since C#'s answers to earlier steps arrive after newer steps, and C#'s again after a rest.
function currentValue(node, target) {
    const isChanging = target.lastChange !== undefined && performance.now() - target.lastChange < restMilliseconds;
    return isChanging ? target.ownValue : Number(attribute(node, "Value") ?? rangeOf(node).minimum);
}

function changeValue(node, target, steps) {
    const { minimum, maximum, step, count } = rangeOf(node);
    const value = currentValue(node, target);
    const turned = (value >= maximum ? count : Math.round((value - minimum) / step)) + steps;
    const position = attribute(node, "IsContinuous") === "true" ? (turned % (count + 1) + count + 1) % (count + 1) : turned;
    const next = Math.round(Math.min(maximum, Math.max(minimum, minimum + position * step)) * 1e9) / 1e9;
    if (steps === 0 || next === value) {
        return;
    }
    target.ownValue = next;
    target.lastChange = performance.now();
    send(node, "changed", String(next));
    const show = node.type === "DigitalCrownRotation" ? () => {} : () => showValue(node, target);
    show();
    clearTimeout(target.rest);
    target.rest = setTimeout(() => {
        show();
        send(node, "idle");
    }, restMilliseconds + 1);
}

function showValue(node, target) {
    const { minimum, maximum, count } = rangeOf(node);
    const value = currentValue(node, target);
    const fraction = maximum > minimum ? (value - minimum) / (maximum - minimum) : 0;
    target.less.disabled = !isEnabled(node) || value <= minimum;
    target.more.disabled = !isEnabled(node) || value >= maximum;
    target.style.setProperty("--fraction", String(fraction));
    if (node.type === "Slider") {
        // With more steps their marks would be too close to each other.
        const marks = count <= (platform === "wearos" ? 9 : 20) ? Math.max(count - 1, 0) : 0;
        setChildren(target.bar, [element("div", "slider-fill"), ...Array.from({ length: marks }, (_, index) => {
            const mark = element("div", index + 1 <= Math.round(fraction * count) ? "slider-mark reached" : "slider-mark");
            mark.style.insetInlineStart = `${(index + 1) / count * 100}%`;
            return mark;
        })]);
    } else if (!node.children.some((child) => child.type === "#text" || isShown(child))) {
        const number = element("span", "stepper-value");
        number.style.color = contentColor(attribute(node, "TextColor")) ?? "";
        number.textContent = new Intl.NumberFormat(appLanguage, { maximumFractionDigits: 9 }).format(value);
        setChildren(target.content, [number]);
        fitNumber(number);
    } else {
        setChildren(target.content, node.children.map((child) => child.element));
    }
}

// A long number is smaller, as in both hosts (Stepper.kt, StepperNodes.swift).
function fitNumber(number) {
    number.style.fontSize = "";
    if (number.scrollWidth > number.clientWidth) {
        const size = parseFloat(getComputedStyle(number).fontSize);
        const smallest = platform === "watchos" ? size * 0.3 : 10;
        const fitting = Math.floor((size * number.clientWidth * 2) / number.scrollWidth) / 2;
        number.style.fontSize = `${Math.max(fitting, smallest)}px`;
    }
}

// Wear OS's stepper fills a page that has nothing else (preview.css), unless the page gives it a place or a size.
const placingAttributes = [
    "HorizontalOptions", "VerticalOptions", "Margin", "WidthRequest", "HeightRequest", "MinimumWidthRequest", "MinimumHeightRequest", "Background",
];

// The mouse wheel stands in for the crown, which turns the tabs above each other: one for each turn, and not in the turn that brought
// a list in the tab to its end. Tabs side by side turn with a swipe on a touchpad, or the wheel and the Shift key.
function turnTabsWithWheel(node, event) {
    const isVertical = attribute(node, "Style") !== "HorizontalPage";
    const distance = isVertical ? event.deltaY : isRightToLeft(node) ? -event.deltaX : event.deltaX;
    const tab = shownTab(node);
    // A control in the tab may have turned already.
    if (distance === 0 || event.defaultPrevented || !tab) {
        return;
    }
    const view = node.element;
    const isNewTurn = view.lastTurn === undefined || performance.now() - view.lastTurn > 200;
    view.lastTurn = performance.now();
    const list = isVertical ? scrollArea(tab)?.element : undefined;
    if (list && (distance > 0 ? list.scrollTop + list.clientHeight < list.scrollHeight - 1 : list.scrollTop > 0)) {
        return;
    }
    event.preventDefault();
    if (isNewTurn) {
        turnTabs(node, view.shownIndex + Math.sign(distance));
    }
}

// As the user does it on the watch: the page hears of it, and can't refuse it.
function turnTabs(node, index) {
    if (index < 0 || index >= tabs(node).length || index === node.element.shownIndex) {
        return;
    }
    node.element.shownIndex = index;
    node.element.knownIndex = index;
    markChanged(node);
    redraw();
    send(node, "selected", String(index));
}

function attribute(node, name) {
    return node.attributes.get(name) ?? null;
}

function isEnabled(node) {
    return attribute(node, "IsEnabled") !== "false" && (node.parent === null || isEnabled(node.parent));
}

function isVisible(node) {
    return attribute(node, "IsVisible") !== "false";
}

// Leaves the elements that stay where they are: one that is taken out for a moment loses the focus and its scroll position.
function setChildren(target, children) {
    const kept = new Set(children);
    for (const child of [...target.childNodes]) {
        if (!kept.has(child) && !leavingBoxes.has(child)) {
            child.remove();
        }
    }
    children.forEach((child, index) => {
        const current = target.childNodes[index];
        if (current !== child) {
            target.insertBefore(child, current ?? null);
        }
    });
}

// The element around a control, a List's row or a Page's slot, which it keeps as long as it needs one.
function wrap(node, className, beside = []) {
    if (node.wrapper?.className !== className) {
        node.wrapper = element("div", className);
    }
    setChildren(node.wrapper, [node.element, ...beside]);
    return node.wrapper;
}

function unwrapped(node) {
    node.wrapper = null;
    return node.element;
}

function pages(stack) {
    return stack.children.filter((child) => child.type === "Page");
}

function isOnTop(page) {
    return Boolean(page.parent) && pages(page.parent).at(-1) === page;
}

function tabs(tabView) {
    return tabView.children.filter((child) => child.type === "Tab");
}

function shownTab(tabView) {
    return tabs(tabView)[tabView.element.shownIndex];
}

// The TabView that fills a page, or a tab.
function tabViewIn(node) {
    if (!isVisible(node)) {
        return undefined;
    }
    return node.type === "TabView" ? node : node.children.map(tabViewIn).find(Boolean);
}

// The page and the shown tab of its TabView, and so on. The last one is on the screen with the title and the toolbars of all of them.
function shownScreens(page) {
    const tabView = tabViewIn(page);
    const tab = tabView && shownTab(tabView);
    return tab ? [page, ...shownScreens(tab)] : [page];
}

function openDialog(stack) {
    return stack.children.find((child) => child.type === "Dialog");
}

function render(node) {
    const target = node.element;
    switch (node.type) {
        case "#text":
            target.textContent = node.text ?? "";
            return;
        case "NavigationStack": {
            showTheme(node);
            readFonts(node);
            showDirection(node);
            const stackPages = pages(node);
            // A sheet's own, for the first page in it. On Wear OS a modal page is one as any other.
            const top = stackPages.at(-1);
            const isClose = platform === "watchos" && top !== undefined && attribute(top, "IsModal") === "true";
            target.back.textContent = isClose ? "✕" : "‹";
            target.back.classList.toggle("close", isClose);
            target.back.setAttribute("aria-label", isClose ? "Close" : attribute(node, "BackText") ?? "Back");
            const dialog = openDialog(node);
            stackPages.forEach((page, index) => {
                page.element.hidden = index !== stackPages.length - 1;
                page.element.inert = Boolean(dialog);
            });
            const back = stackPages.length > 1 ? [target.back] : [];
            setChildren(watchCase, platform === "wearos" ? back : []);
            setChildren(target, [
                ...stackPages.map((page) => page.element),
                ...(platform === "watchos" ? back : []),
                ...(dialog ? [dialog.element] : []),
            ]);
            // The notifications that the app draws itself, which aren't on its screen.
            const notifications = node.children.filter((child) => child.type === "Notification").map((notification) => ({
                id: Number(attribute(notification, "Id")),
                element: notification.element,
                isInteractive: attribute(notification, "IsInteractive") === "true",
            }));
            simulation?.showNotificationViews(notifications);
            return;
        }
        case "Dialog":
            renderDialog(node, target);
            return;
        case "Notification":
            setChildren(target, node.children.map(unwrapped));
            return;
        case "List": {
            // The rows of the other ones look alike in the watchOS frame. On Wear OS they are bent, apart from Plain ones (bendRows).
            target.classList.toggle("carousel", attribute(node, "Style") === "Carousel");
            const items = listItems(node);
            const first = items.find(isShown);
            const starts = sectionStarts(node);
            setChildren(target, refreshIndicators(node).concat(items.map((child) => {
                // What is shown on the screen's edges takes no row.
                if (child.type.startsWith("Wear.") || child.type === "ToolbarItem") {
                    return unwrapped(child);
                }
                if (sectionTypes.has(child.type)) {
                    child.element.classList.toggle("first", child === first);
                    return unwrapped(child);
                }
                if (child.type === "MissingRows") {
                    return child.element;
                }
                const row = wrap(child, "row", swipeItemsBeside(child));
                row.classList.toggle("section-start", starts.has(child));
                const view = [child, child.parent].find((around) => around?.type === "SwipeView");
                if (view) {
                    view.element.row = row;
                }
                return row;
            })));
            return;
        }
        case "SectionHeader":
        case "SectionFooter":
            setChildren(target, node.children.map((child) => child.element));
            return;
        case "Section":
            // In a List its rows are the List's (listItems).
            if (!isInList(node)) {
                target.style.gap = defaultColumnGap;
                setChildren(target, node.children.filter((child) => !isEmptyPart(child)).map(unwrapped));
            }
            return;
        case "Virtualize":
            // In a List its rows are the List's (listItems), and only those near the screen exist. Anywhere else all of them do.
            if (!isInList(node)) {
                target.style.gap = defaultColumnGap;
                setChildren(target, node.children.map(onlyControl).map(unwrapped));
                tellShownRows(node, 0, itemIds(node).length - 1);
            }
            return;
        case "VirtualizeItem":
        case "SwipeView":
            // Its only control is the List's row, or that of the Virtualize.
            if (onlyControl(node) === node || (node.type === "SwipeView" && !isInList(node))) {
                target.style.gap = defaultColumnGap;
                setChildren(target, node.children.filter(isShown).map(unwrapped));
            }
            return;
        case "LeftItems":
        case "RightItems":
            return;
        case "SwipeItem": {
            const text = attribute(node, "Text") ?? "";
            const glyph = iconGlyph(node);
            target.classList.toggle("destructive", attribute(node, "IsDestructive") === "true");
            target.title = glyph ? text : "";
            setOrRemove(target, "aria-label", text);
            setOrRemove(target, "data-automation-id", attribute(node, "AutomationId"));
            target.replaceChildren(glyph ?? document.createTextNode(text));
            target.style.background = cssColor(attribute(node, "Background")) ?? "";
            target.style.color = cssColor(attribute(node, "TextColor")) ?? "";
            return;
        }
        case "LabeledContent": {
            const value = attribute(node, "Value");
            target.text.textContent = attribute(node, "Text") ?? "";
            if (value === null) {
                setChildren(target.setting, node.children.map((child) => child.element));
            } else {
                target.setting.textContent = value;
            }
            setChildren(target, [target.text, target.setting]);
            return;
        }
        case "NavigationLink": {
            const value = attribute(node, "Value");
            renderText(node, target.text, attribute(node, "Text") ?? "");
            target.setting.textContent = value ?? "";
            setChildren(target.texts, value ? [target.text, target.setting] : [target.text]);
            target.disabled = !isEnabled(node);
            return;
        }
        case "Card":
            renderCard(node, target);
            return;
        case "TabView": {
            const index = Number(attribute(node, "SelectedIndex") ?? 0);
            if (index !== target.knownIndex) {
                target.knownIndex = index;
                target.shownIndex = index;
            }
            const all = tabs(node);
            target.shownIndex = Math.max(0, Math.min(target.shownIndex, all.length - 1));
            all.forEach((tab, tabIndex) => {
                tab.element.hidden = tabIndex !== target.shownIndex;
            });
            target.className = `tab-view ${attribute(node, "Style") === "HorizontalPage" ? "horizontal" : "vertical"}`;
            setChildren(target.dots, all.map((tab, tabIndex) => {
                const dot = element("button", tabIndex === target.shownIndex ? "tab-dot shown" : "tab-dot");
                dot.setAttribute("aria-label", `${tabIndex + 1} / ${all.length}`);
                dot.onclick = () => turnTabs(node, tabIndex);
                return dot;
            }));
            setChildren(target, [...all.map((tab) => tab.element), target.dots]);
            return;
        }
        case "Page":
        case "Tab": {
            // A page that doesn't scroll gives each control with VerticalOptions an equal share of the height the others
            // leave, as the hosts do, and places it in its share.
            const isScrolling = scrolls(node);
            showDirection(node);
            const shown = node.children.filter(isShown);
            for (const child of shown) {
                child.element.classList?.toggle("fills-screen", shown.length === 1 && (attribute(child, "FillsScreen") === "true" || child.type === "Apple.NowPlayingView"));
            }
            if (node.overflow) {
                const isOnEdge = (child) => child.type.startsWith("Wear.");
                setChildren(node.overflow.element, node.children.filter((child) => !isOnEdge(child)).map(unwrapped));
                setChildren(target, [node.overflow.element, ...node.children.filter(isOnEdge).map(unwrapped)]);
            } else {
                setChildren(target, node.children.map((child) => {
                    const vertical = attribute(child, "VerticalOptions");
                    if (isScrolling || vertical === null || child.type === "#text") {
                        return unwrapped(child);
                    }
                    const slot = wrap(child, "slot");
                    slot.style.justifyContent = vertical === "Start" ? "flex-start" : vertical === "End" ? "flex-end" : "center";
                    return slot;
                }));
            }
            showBackground(node, target.style, animationOf(node, "BackgroundAnimation"));
            return;
        }
        case "Grid": {
            target.style.columnGap = spacing(node, "ColumnSpacing", defaultGap);
            target.style.rowGap = spacing(node, "RowSpacing", defaultColumnGap);
            target.style.gridTemplateColumns = gridColumns(node);
            setChildren(target, node.children.map((child) => child.element));
            gridRows(node).forEach((row, index) => {
                const cells = row.type === "GridRow" ? gridCells(row) : [row];
                cells.forEach((cell, column) => {
                    cell.element.style.gridRow = String(index + 1);
                    cell.element.style.gridColumn = row.type === "GridRow" ? String(column + 1) : "1 / -1";
                });
            });
            return;
        }
        case "ZStack":
        case "ViewThatFits":
            setChildren(target, node.children.map((child) => child.element));
            return;
        case "Spacer":
            target.style.setProperty("--least-length", `${attribute(node, "MinLength") ?? 0}px`);
            return;
        case "GridRow":
            // In a Grid its cells are the Grid's.
            target.className = node.parent?.type === "Grid" ? "grid-row" : "hstack";
        // falls through
        case "VStack":
        case "HStack": {
            const isRow = target.classList.contains("hstack");
            target.style.gap = spacing(node, "Spacing", isRow ? defaultGap : defaultColumnGap);
            setChildren(target, node.children.map((child) => isRow && platform === "watchos" && child.type === "IconButton" ? wrap(child, "row-share") : child.element));
            return;
        }
        case "HorizontalScrollView":
            target.scrolled.style.gap = defaultGap;
            setChildren(target.scrolled, node.children.map((child) => child.element));
            return;
        case "Label": {
            target.className = `label ${(attribute(node, "Style") ?? "Body").toLowerCase()}`;
            const text = element("span", "text");
            target.replaceChildren(text);
            const previousText = node.shownText;
            node.shownText = labelText(node);
            renderText(node, text, node.shownText);
            const rolls = attribute(node, "ContentTransition") === "NumericText";
            text.className += isCounting(node) || rolls ? " counting" : "";
            if (rolls && previousText !== undefined && previousText !== node.shownText) {
                rollingLabels.push({ node, span: text, from: previousText, to: node.shownText });
            }
            followTime(node, isCounting(node));
            return;
        }
        case "Button":
            renderButton(node, target);
            return;
        case "IconButton":
            showButtonLook(node, target);
            setChildren(target, [iconGlyph(node, iconButtonSide(node))].filter((glyph) => glyph !== null));
            return;
        case "CheckBox":
        case "RadioButton":
            target.text.textContent = attribute(node, "Text") ?? "";
            target.input.disabled = !isEnabled(node);
            target.input.checked = attribute(node, "IsChecked") === "true";
            target.classList.toggle("split", node.events.has("click"));
            return;
        case "Toggle":
            target.text.textContent = attribute(node, "Text") ?? "";
            target.input.disabled = !isEnabled(node);
            target.input.checked = attribute(node, "IsOn") === "true";
            return;
        case "ProgressView":
            renderProgress(node);
            return;
        case "Picker":
            renderPicker(node);
            break;
        case "DatePicker":
        case "TimePicker":
            renderDateOrTime(node);
            break;
        case "DurationPicker":
            renderDuration(node);
            return;
        case "PickerGroup":
            setChildren(target, node.children.map((child) => child.element));
            return;
        case "TextField":
        case "Editor":
            target.placeholder = attribute(node, "Placeholder") ?? "";
            target.disabled = !isEnabled(node);
            target.readOnly = attribute(node, "IsReadOnly") === "true";
            if (node.type === "TextField") {
                target.type = attribute(node, "IsPassword") === "true" ? "password" : "text";
            }
            setOrRemove(target, "maxlength", attribute(node, "MaxLength"));
            setOrRemove(target, "inputmode", inputModes[attribute(node, "Keyboard")] ?? null);
            showText(node);
            return;
        case "Image":
            renderImage(node, target);
            return;
        case "Gauge":
            renderGauge(node, target);
            return;
        case "Stepper":
            target.classList.toggle("placed", placingAttributes.some((name) => node.attributes.has(name)));
            showValue(node, target);
            return;
        case "Slider":
            showValue(node, target);
            return;
        case "NativeView": {
            const create = window.watchiousNativeViews[attribute(node, "ViewName")];
            if (create) {
                target.showNativeView ??= create(target);
            } else {
                target.textContent = [attribute(node, "ViewName") ?? "", ...nativeParts(node)].join("\n");
            }
            return;
        }
        case "NativePart":
            return;
        case "Apple.NowPlayingView":
            target.hidden = platform !== "watchos";
            return;
        case "Shape":
            renderShape(node);
            return;
        case "GraphicsView":
            renderDrawing(node);
            return;
        case "Chart":
            renderChart(node);
            return;
        case "ToolbarItem":
            return;
        case "Wear.TimeText": {
            target.hidden = platform !== "wearos";
            const text = attribute(node, "Text");
            const time = new Date().toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" });
            const parts = [text, time].filter(Boolean).map((part) => {
                const span = element("span");
                span.textContent = part;
                return span;
            });
            target.replaceChildren(...(parts.length > 1 ? [parts[0], document.createTextNode(" · "), parts[1]] : parts));
            return;
        }
        case "Wear.CurvedText":
            target.hidden = platform !== "wearos";
            renderCurvedText(node.id, attribute(node, "Text") ?? "", target);
            return;
        default:
            setChildren(target, node.children.map((child) => child.element));
    }
}

// The FlowDirection (FlowDirection.cs) of the NavigationStack, which has the theme's, or of a page. Without one, it is as around it.
function showDirection(node) {
    node.element.dir = { LeftToRight: "ltr", RightToLeft: "rtl" }[attribute(node, "FlowDirection")] ?? "";
}

// Whether the layout that a control is in runs from right to left.
function isRightToLeft(node) {
    for (let around = node; around; around = around.parent) {
        const direction = around.attributes.has("FlowDirection") ? attribute(around, "FlowDirection") : null;
        if (direction !== null) {
            return direction === "RightToLeft";
        }
    }
    return isWatchRightToLeft;
}

// As a text's first letter does, in any layout.
function startsRightToLeft(text) {
    return /^\P{L}*[\p{Script=Arabic}\p{Script=Hebrew}\p{Script=Syriac}\p{Script=Thaana}\p{Script=Nko}]/u.test(text);
}

// As the platform's own dialogs. Wear OS shows an alert's two buttons as ✓ and ✕, a single one at the bottom edge, and lists an
// action sheet's. watchOS lists them all, but the cancel button of an action sheet or a prompt is a ✕ at the top.
function renderDialog(node, target) {
    if (attribute(node, "Style") === "Confirmation") {
        renderConfirmation(node, target);
        return;
    }
    const buttons = node.children.filter((child) => child.type === "Button");
    const fields = node.children.filter((child) => child.type === "TextField");
    const isSheet = attribute(node, "Style") === "ActionSheet";
    const hasIcons = platform === "wearos" && !isSheet && buttons.length === 2;
    const isEdge = platform === "wearos" && !isSheet && buttons.length === 1;
    const hasClose = platform === "watchos" && (isSheet || fields.length > 0);
    target.className = `dialog${isSheet ? " sheet" : ""}${hasIcons ? " icons" : ""}${isEdge ? " edge" : ""}${hasClose ? " closable" : ""}`;
    target.heading.textContent = attribute(node, "Title") ?? "";
    target.message.textContent = attribute(node, "Message") ?? "";
    setChildren(target.buttons, buttons.map((button) => button.element));
    setChildren(target, [
        ...(hasClose ? [target.close] : []),
        target.heading,
        ...(attribute(node, "Message") === null ? [] : [target.message]),
        ...fields.map((field) => field.element),
        target.buttons,
    ]);
}

// The text of a Label and a Button (TextControl.cs) in its span.
function renderText(node, span, text) {
    const mode = attribute(node, "LineBreakMode") ?? "WordWrap";
    // Without a limit of its own a Button has three lines on both watches.
    const maxLines = attribute(node, "MaxLines") ?? (mode !== "WordWrap" ? "1" : node.type === "Button" || node.type === "NavigationLink" ? "3" : null);
    span.mayBeCut = node.attributes.has("MaxLines");
    span.style.webkitLineClamp = maxLines === null || maxLines === "1" ? "" : maxLines;
    span.className = "text";
    // A line loses what is at its end.
    const [direction, opposite] = startsRightToLeft(text) ? ["rtl", "ltr"] : ["ltr", "rtl"];
    span.style.direction = mode === "HeadTruncation" ? opposite : mode === "MiddleTruncation" || maxLines === "1" ? direction : "";
    if (mode === "HeadTruncation") {
        span.className += " one-line head";
        const isolated = element("bdi");
        isolated.textContent = text;
        span.replaceChildren(isolated);
    } else if (mode === "MiddleTruncation") {
        // Two halves that lose the same width: the first one at its end and the second one at its start.
        span.className += " middle";
        const letters = Array.from(text);
        const start = element("span", "one-line");
        start.textContent = letters.slice(0, Math.ceil(letters.length / 2)).join("");
        const end = element("span", "one-line head");
        end.style.direction = opposite;
        const isolated = element("bdi");
        isolated.textContent = letters.slice(Math.ceil(letters.length / 2)).join("");
        end.append(isolated);
        span.replaceChildren(start, end);
    } else {
        span.textContent = text;
        span.className += maxLines === null ? "" : maxLines === "1" ? " one-line" : " some-lines";
    }

    const style = node.element.style;
    style.fontFamily = fontFamily(node);
    const fontSize = attribute(node, "FontSize");
    const fontAttributes = (attribute(node, "FontAttributes") ?? "").split(", ");
    const decorations = node.type === "Label" ? attribute(node, "TextDecorations") : null;
    style.fontSize = fontSize === null ? "" : `${ownTextSizeOnWatch(Number(fontSize))}px`;
    style.fontWeight = fontAttributes.includes("Bold") ? "700" : "";
    style.fontStyle = fontAttributes.includes("Italic") ? "italic" : "";
    style.textDecoration = (decorations ?? "").replace("Underline", "underline").replace("Strikethrough", "line-through").replace(",", "");
}

// The app's own fonts (ConfigureFonts): their files, by the names that a FontFamily has, and the CSS names of those that a text has needed.
let fontFiles = new Map();
const fontFaces = new Map();

function readFonts(stack) {
    const fonts = (attribute(stack, "Fonts") ?? "").split("\n").filter((font) => font.includes("="));
    fontFiles = new Map(fonts.map((font) => [font.slice(0, font.lastIndexOf("=")), font.slice(font.lastIndexOf("=") + 1)]));
}

// "" for the watch's own.
function fontFamily(node) {
    const name = attribute(node, "FontFamily");
    return name === null ? "" : familyOf(name, node);
}

function familyOf(name, node) {
    const file = fontFiles.get(name);
    if (file === undefined) {
        console.warn(`Watchious: unknown FontFamily value ${name} on ${node.type}`);
        return "";
    }
    if (!fontFaces.has(file)) {
        fontFaces.set(file, `app-font-${fontFaces.size}`);
        loadFont(file);
    }
    return `${fontFaces.get(file)}, system-ui, sans-serif`;
}

function loadFont(file) {
    if (typeof FontFace === "undefined") {
        return;
    }
    const font = new FontFace(fontFaces.get(file), `url("fonts/${encodeURIComponent(file)}")`);
    document.fonts.add(font);
    font.load().then(fitPage, () => console.warn(`Watchious: the app has no font ${file} that the browser can read. The fonts of ConfigureFonts are in the project's Resources/Fonts.`));
}

// The lines of a long text go where the Label itself is, unless it has an alignment of its own.
function alignText(node) {
    const placed = ["Start", "End"].find((options) => options === attribute(node, "HorizontalOptions"));
    const alignment = (attribute(node, "HorizontalTextAlignment") ?? placed ?? "").toLowerCase();
    node.element.style.textAlign = { start: "var(--start)", end: "var(--end)" }[alignment] ?? alignment;
    node.element.style.justifyContent = alignment;
}

// As in MAUI, a text with an alignment of its own has the whole width to align in.
function spansWidth(label) {
    return attribute(label, "HorizontalTextAlignment") !== null && !keepWidthOptions.includes(attribute(label, "HorizontalOptions"));
}

// The icon that a control names, or null.
function iconGlyph(node, size = null) {
    const glyph = window.watchiousIcons.glyph(platform, {
        appleSymbol: attribute(node, "AppleSymbol"),
        materialIcon: attribute(node, "MaterialIcon"),
        icon: attribute(node, "Icon"),
    });
    if (glyph?.classList.contains("material-icon")) {
        glyph.style.fontSize = size === null ? "" : `${size}px`;
    }
    return glyph;
}

// What a screen reader says for an icon that nothing else names: "Chevron left" for ChevronLeft.
function iconName(node) {
    const name = attribute(node, "Icon") || attribute(node, platform === "watchos" ? "AppleSymbol" : "MaterialIcon");
    return name ? name.replace(/(?<=[a-z0-9])[A-Z]/g, (letter) => ` ${letter.toLowerCase()}`) : null;
}

function renderButton(node, target) {
    const text = attribute(node, "Text") ?? "";
    const secondaryText = isCompact(node) ? "" : attribute(node, "SecondaryText") ?? "";
    const glyph = iconGlyph(node);
    renderText(node, target.text, text);
    target.secondaryText.textContent = secondaryText;
    setChildren(target.texts, secondaryText ? [target.text, target.secondaryText] : [target.text]);
    if (glyph === null) {
        setChildren(target, [secondaryText ? target.texts : target.text]);
    } else {
        setChildren(target, text || secondaryText ? [glyph, target.texts] : [glyph]);
    }
    target.classList.toggle("with-icon", glyph !== null);
    target.classList.toggle("icon-only", glyph !== null && !text && !secondaryText);
    showButtonLook(node, target);
}

function createCard(node) {
    const card = element("div", "card");
    card.heading = element("div", "card-heading");
    card.name = element("span", "card-title");
    card.time = element("span", "card-time");
    card.subtitle = element("div", "card-subtitle");
    card.parts = element("div", "card-parts");
    // Not for a click on a control in it.
    card.onclick = (event) => {
        if (isClickableCard(node) && event.target.closest(clickableControls) === card) {
            send(node, "click");
        }
    };
    card.onkeydown = (event) => {
        if (event.target === card && (event.key === "Enter" || event.key === " ")) {
            event.preventDefault();
            card.click();
        }
    };
    return card;
}

// With a title that would break beside the time, an Apple Watch has the time above it, beside the icon.
function placeTime(heading) {
    const parts = [...heading.children];
    const isBroken = parts.some((part) => part.className === "card-time")
        && parts.reduce((width, part) => width + widthAs(part, "as-ideal"), 4 * parts.length) > heading.clientWidth;
    heading.classList.toggle("stacked", isBroken);
}

// Material has the subtitle under the content, and without content the time above the title.
function renderCard(node, target) {
    const [title, time, subtitle] = ["Title", "Time", "Subtitle"].map((name) => attribute(node, name));
    const glyph = iconGlyph(node);
    const isWearOS = platform === "wearos";
    const hasParts = node.children.some((child) => child.type === "#text" || isShown(child));
    target.time.textContent = time ?? "";
    target.subtitle.textContent = subtitle ?? "";
    setChildren(target.name, [...(glyph && isWearOS ? [glyph] : []), document.createTextNode(title ?? "")]);
    setChildren(target.heading, [...(glyph && !isWearOS ? [glyph] : []), ...(title || (glyph && isWearOS) ? [target.name] : []), ...(time ? [target.time] : [])]);
    if (isWearOS) {
        target.heading.classList.toggle("stacked", !hasParts);
    }
    target.parts.style.gap = defaultColumnGap;
    setChildren(target.parts, node.children.map((child) => child.element));
    const texts = title || glyph || time ? [target.heading] : [];
    const under = subtitle ? [target.subtitle] : [];
    setChildren(target, isWearOS ? [...texts, target.parts, ...under] : [...texts, ...under, target.parts]);
    target.classList.toggle("clickable", isClickableCard(node));
    if (isClickableCard(node)) {
        target.setAttribute("tabindex", "0");
    } else {
        target.removeAttribute("tabindex");
    }
}

function isClickableCard(node) {
    return node.events.has("click") && isEnabled(node);
}

// What is behind a card's texts. The Background shows until the picture is loaded, or for good when it can't be.
function showCardBackground(node, style, animation) {
    const isOutlined = attribute(node, "Style") === "Outlined";
    const source = attribute(node, "BackgroundImageSource");
    const address = source && !isWithoutFills() && pictureAddress(source);
    const isLoaded = loadedPictures.has(address);
    if (address && !isLoaded) {
        const loading = new Image();
        loading.onload = () => {
            loadedPictures.add(address);
            if (nodes.get(node.id) === node) {
                applyViewProperties(node);
            }
        };
        loading.src = address;
    }
    const background = cssBackground(node);
    if (background !== "" && !isLoaded) {
        showBackground(node, style, animation);
    } else {
        node.background = null;
        style.background = isLoaded ? `linear-gradient(#00000080, #00000080), url("${address}") center / cover no-repeat ${isOutlined ? "" : ", var(--surface)"}`
            : isOutlined ? "transparent" : "";
    }
    style.boxShadow = isOutlined ? `inset 0 0 0 1px ${platform === "wearos" ? "#948f9a" : "#ffffff59"}` : "";
    node.element.classList.toggle("filled", isLoaded || background !== "");
    node.element.classList.toggle("with-picture", isLoaded);
    node.element.style.color = isLoaded ? "#ffffff" : contentColor(attribute(node, "TextColor")) ?? "";
}

function isCompact(node) {
    return attribute(node, "Size") === "Compact";
}

// How it looks depends on its Style, Role and Size (ButtonStyle.cs). A dialog's buttons only have a Role, and looks of their own.
function showButtonLook(node, target) {
    const role = attribute(node, "Role");
    const style = attribute(node, "Style") ?? "Automatic";
    const isInDialog = node.parent?.type === "Dialog";
    const automatic = platform === "watchos" ? "automatic" : node.type === "IconButton" ? "tonal" : role === "Cancel" ? "outlined" : "filled";
    const look = style === "Automatic" ? automatic : style === "Outlined" && platform === "watchos" ? "tonal" : style.toLowerCase();
    for (const name of ["automatic", "filled", "tonal", "outlined", "plain"]) {
        target.classList.toggle(`look-${name}`, name === look && !isInDialog);
    }
    target.classList.toggle("destructive", role === "Destructive");
    target.classList.toggle("cancel", role === "Cancel");
    target.classList.toggle("compact", isCompact(node));
    target.disabled = !isEnabled(node);
}

// The icon's part of an IconButton that has a size of its own, as in the platform's.
function iconButtonSide(node) {
    const sides = ["WidthRequest", "HeightRequest"].map((name) => attribute(node, name)).filter((side) => side !== null).map(Number);
    if (sides.length === 0) {
        return null;
    }
    const side = Math.min(...sides);
    return platform === "watchos" ? side * 0.42 : side >= 60 ? 32 : Math.max(24, side / 2);
}

function renderImage(node, target) {
    const width = attribute(node, "WidthRequest");
    const height = attribute(node, "HeightRequest");
    const tint = contentColor(attribute(node, "TintColor"));
    // An icon and a tinted picture get it from there.
    target.style.color = tint ?? "";
    const glyph = iconGlyph(node, height || width ? Math.min(width ?? Infinity, height ?? Infinity) : null);
    target.classList.toggle("picture", glyph === null);
    if (glyph !== null) {
        target.replaceChildren(glyph);
        return;
    }

    const source = attribute(node, "Source") ?? "";
    const placeholder = attribute(node, "Placeholder");
    const image = element("img");
    image.src = pictureAddress(source);
    image.onload = fitPage;
    if (placeholder !== null) {
        showPlaceholder(target, image, placeholder);
    }
    // The Description is on the control (applyAccessibility).
    image.alt = "";
    image.style.width = width ? `${width}px` : isPictureAcrossWidth(node) ? "100%" : "";
    image.style.height = height ? `${height}px` : "";
    image.style.minWidth = pixels(attribute(node, "MinimumWidthRequest"));
    image.style.minHeight = pixels(attribute(node, "MinimumHeightRequest"));
    const [fit, maskSize] = aspects[attribute(node, "Aspect") ?? "AspectFit"] ?? aspects.AspectFit;
    image.style.objectFit = fit;
    if (tint === null) {
        target.replaceChildren(image);
        return;
    }
    // CSS can't color a picture, but can cut a color out by one.
    image.style.opacity = "0";
    const color = element("span", "picture-tint");
    color.style.mask = `url("${image.src}") center / ${maskSize} no-repeat`;
    target.replaceChildren(image, color);
}

// The app's images are on this server.
function pictureAddress(source) {
    return /^(https?|data):/.test(source) ? source : `images/${encodeURIComponent(source)}`;
}

// Until the picture is loaded, or for good when it can't be.
function showPlaceholder(target, image, placeholder) {
    const address = image.src;
    if (loadedPictures.has(address)) {
        return;
    }
    const loading = new Image();
    loading.onload = () => {
        loadedPictures.add(address);
        // The page may show another picture by now.
        if (target.contains(image)) {
            image.src = address;
            target.querySelector(".picture-tint")?.style.setProperty("mask-image", `url("${address}")`);
        }
    };
    loading.src = address;
    image.src = pictureAddress(placeholder);
}

const loadedPictures = new Set();

// MAUI's Aspect as an object-fit, and as a mask's size.
const aspects = { AspectFit: ["contain", "contain"], AspectFill: ["cover", "cover"], Fill: ["fill", "100% 100%"], Center: ["none", "auto"] };

function pixels(size) {
    return size === null ? "" : `${size}px`;
}

function isPictureAcrossWidth(node) {
    return node.type === "Image" && !isPlacedInRow(node) && attribute(node, "HorizontalOptions") === "Fill" && attribute(node, "WidthRequest") === null
        && iconGlyph(node) === null;
}

// Which of its texts show where is in GaugeStyle.cs.
function renderGauge(node, target) {
    const from = Number(attribute(node, "From") ?? 0);
    const through = Number(attribute(node, "Through") ?? 1);
    const value = Number(attribute(node, "Value") ?? from);
    target.style.setProperty("--fraction", through > from ? (value - from) / (through - from) : 0);
    const [name, current, minimum, maximum] = ["Text", "CurrentValueText", "MinimumText", "MaximumText"].map((part) => attribute(node, part) || null);
    const part = (className, text) => {
        const created = element("span", className);
        created.textContent = text;
        return created;
    };
    const parts = (className, ...texts) => texts.filter((text) => text !== null).map((text) => part(className, text));
    target.title = name ?? "";
    switch (attribute(node, "Style")) {
        case "Circular": {
            target.className = "gauge circle open";
            const gap = element("span", "gauge-gap");
            gap.append(...(minimum ?? maximum ? parts("gauge-end", minimum, maximum) : parts("gauge-end", name)));
            target.replaceChildren(...parts("gauge-value", current), gap);
            return;
        }
        case "CircularCapacity":
            target.className = "gauge circle";
            target.replaceChildren(...parts("gauge-value", current ?? name));
            return;
        case "LinearCapacity": {
            target.className = "gauge bar capacity";
            const middle = element("div", "gauge-middle");
            middle.append(part("gauge-name", name ?? ""), element("div", "gauge-track"), part("gauge-current", current ?? ""));
            target.replaceChildren(...parts("gauge-end", minimum), middle, ...parts("gauge-end", maximum));
            return;
        }
        default:
            target.className = "gauge bar";
            target.replaceChildren(...parts("gauge-end", minimum ?? current), element("div", "gauge-track"), ...parts("gauge-end", maximum));
    }
}

const toolbarType = "ToolbarRow";

function toolbarItems(node) {
    // A tab shows its own.
    if (!isVisible(node) || node.type === "TabView") {
        return [];
    }
    return node.type === "ToolbarItem" ? [node] : node.children.flatMap(toolbarItems);
}

function placementOf(item) {
    const placement = attribute(item, "Placement");
    return ["TopLeading", "TopTrailing", "Bottom"].includes(placement) ? placement : "Primary";
}

function toolbarButton(item, className) {
    const button = item.element.button;
    const glyph = iconGlyph(item);
    const text = attribute(item, "Text") ?? "";
    button.className = glyph ? `${className} icon-only` : className;
    button.disabled = !isEnabled(item);
    button.title = glyph ? text : "";
    applyAccessibility(item, button);
    if (glyph) {
        button.replaceChildren(glyph);
    } else {
        button.textContent = text;
    }
    return button;
}

// The page's title, and its ToolbarItems, wherever they are in its markup, with the hosts' rules (ToolbarItemPlacement.cs): each
// further item of a place that holds one goes to the bottom. watchOS has bars above and below the content; Wear OS has rows in what
// the page scrolls, and its edge button. The shown tab of a page has the ones of its page too, after its own.
function showAroundPage(page) {
    if (isOnTop(page)) {
        page.parent.element.back.hidden = !isBackEnabled(page);
    }
    const screens = shownScreens(page);
    for (const covered of screens.slice(0, -1)) {
        const area = scrollArea(covered);
        if (area) {
            surround(area.element, [], []);
        }
        surround(covered.element, [], []);
    }
    screens.reverse();
    showAroundContent(page, screens[0], screens.flatMap(toolbarItems), screens.map((screen) => attribute(screen, "Title")).find((title) => title !== null) ?? null);
}

function showAroundContent(stackPage, page, items, title) {
    const [primary, leading, trailing] = ["Primary", "TopLeading", "TopTrailing"].map((placement) => items.find((item) => placementOf(item) === placement));
    const others = items.filter((item) => item !== primary && item !== leading && item !== trailing).map((item) => toolbarButton(item, "toolbar-button"));
    const { topBar, bottomBar, titleRow } = page.element;
    const area = scrollArea(page);
    titleRow.element.textContent = title ?? "";
    // On Wear OS only a page that has a List or ScrollView shows it.
    const titles = title === null || (page.overflow && platform === "wearos") ? [] : [titleRow.element];
    const top = [leading, trailing].map((item) => (item ? toolbarButton(item, "toolbar-button") : null));
    if (platform === "watchos") {
        // They are the NavigationStack's in SwiftUI, and don't follow a page's own FlowDirection.
        const direction = isRightToLeft(stackPage.parent) ? "rtl" : "ltr";
        for (const row of [topBar, bottomBar, titleRow]) {
            row.element.dir = direction;
        }
        setChildren(topBar.element, top.map((button) => button ?? element("span")));
        if (primary) {
            const half = Math.ceil(others.length / 2);
            const sides = [others.slice(0, half), others.slice(half)].map((buttons) => {
                const side = element("span", "toolbar-side");
                side.append(...buttons);
                return side;
            });
            setChildren(bottomBar.element, [sides[0], toolbarButton(primary, "toolbar-button main"), sides[1]]);
        } else {
            setChildren(bottomBar.element, others);
        }
        bottomBar.element.classList.toggle("around", Boolean(primary));
        // As SwiftUI: large above the content of the first page, small under the clock of an opened one.
        const isOpened = Boolean(stackPage.parent) && pages(stackPage.parent)[0] !== stackPage;
        page.element.classList.toggle("opened", isOpened);
        const isLarge = !isOpened && !leading && !trailing;
        titleRow.element.className = `page-title${isLarge ? " large" : trailing ? " beside-item" : ""}`;
        const scrolledTitles = isLarge && area ? titles : [];
        if (area) {
            surround(area.element, scrolledTitles, []);
        }
        const hasTop = Boolean(leading || trailing);
        const hasBottom = Boolean(primary) || others.length > 0;
        page.element.classList.toggle("has-top-bar", hasTop);
        page.element.classList.toggle("has-bottom-bar", hasBottom);
        surround(page.element, [...(scrolledTitles.length > 0 ? [] : titles), ...(hasTop ? [topBar.element] : [])], hasBottom ? [bottomBar.element] : []);
        if (leading && isOnTop(stackPage)) {
            stackPage.parent.element.back.hidden = true;
        }
        return;
    }

    setChildren(topBar.element, top.filter(Boolean));
    setChildren(bottomBar.element, others);
    const edge = primary ? [toolbarButton(primary, "edge-button")] : [];
    if (area) {
        surround(area.element, [...titles, ...(topBar.element.childNodes.length > 0 ? [topBar.element] : [])], [...(others.length > 0 ? [bottomBar.element] : []), ...edge]);
        surround(page.element, [], []);
    } else {
        // Both, even when one is empty: the space that is left is shared above and below the content.
        const hasRows = topBar.element.childNodes.length + others.length > 0;
        surround(page.element, hasRows ? [topBar.element] : [], [...(hasRows ? [bottomBar.element] : []), ...edge]);
    }
}

// Around the element's own children, in place of what the title and the toolbar had there before.
function surround(target, before, after) {
    const own = [...target.childNodes].filter((child) => !/^(page-title|toolbar|edge-button)\b/.test(child.className ?? ""));
    setChildren(target, [...before, ...own, ...after]);
}

function scrollArea(node) {
    // A tab's own.
    if (!isVisible(node) || node.type === "TabView") {
        return undefined;
    }
    if (node.overflow) {
        return node.overflow;
    }
    return node.type === "List" || node.type === "ScrollView" ? node : node.children.map(scrollArea).find(Boolean);
}

// The title's or toolbar's row at the start or end of what the page scrolls.
function pageRow(area, name) {
    let page = area;
    while (page.type !== "Page" && page.type !== "Tab") {
        page = page.parent;
    }
    const row = page.element[name];
    return [...area.element.childNodes].includes(row.element) && row.element.childNodes.length > 0 ? row : null;
}

// Closes by itself. As on the watch, Wear OS shows a short text along the edge of a round screen.
function renderConfirmation(node, target) {
    const kind = attribute(node, "Kind") ?? "Success";
    const text = attribute(node, "Title") ?? "";
    const maxAngle = kind === "OpenOnPhone" ? 200 : 120;
    const isCurved = platform === "wearos" && shownWatch.isRound
        && textWidth(text, `600 ${textSizeOnWatch(18)}px Roboto, system-ui, sans-serif`) <= (maxAngle * Math.PI / 180) * (shownWatch.width / 2 - 14);
    target.className = `dialog confirmation ${kind.toLowerCase()}${isCurved ? " along-edge" : ""}`;
    target.setAttribute("role", "status");
    target.heading.textContent = text;
    if (isCurved) {
        renderCurvedText(node.id, text, target.curvedText, 8);
    }
    setChildren(target, [target.icon, isCurved ? target.curvedText : target.heading]);

    const duration = Number(attribute(node, "Duration") ?? (platform === "wearos" ? 4000 : 2000));
    target.closing ??= setTimeout(() => {
        if (nodes.get(node.id) === node) {
            send(node, "dismissed");
        }
    }, duration);
}

function textWidth(text, font) {
    const context = document.createElement("canvas").getContext("2d");
    context.font = font;
    return context.measureText(text).width;
}

// Text along the bottom of the round screen, read from left to right. Its path's id is the node's, as a page under the
// shown one keeps its own curved text in the document. The depth is how far its baseline is from the screen's edge.
function renderCurvedText(id, text, target, depth = 14) {
    const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    const { width, height } = shownWatch;
    const radius = Math.min(width, height) / 2 - depth;
    svg.setAttribute("viewBox", `0 0 ${width} ${height}`);
    const path = document.createElementNS(svg.namespaceURI, "path");
    path.setAttribute("id", `curved-text-path-${id}`);
    path.setAttribute("d", `M ${width / 2 - radius} ${height / 2} A ${radius} ${radius} 0 0 0 ${width / 2 + radius} ${height / 2}`);
    path.setAttribute("fill", "none");
    const textElement = document.createElementNS(svg.namespaceURI, "text");
    const textPath = document.createElementNS(svg.namespaceURI, "textPath");
    textPath.setAttribute("href", `#curved-text-path-${id}`);
    textPath.setAttribute("startOffset", "50%");
    textPath.setAttribute("text-anchor", "middle");
    textPath.textContent = text;
    textElement.append(textPath);
    svg.append(path, textElement);
    target.replaceChildren(svg);
}

const sectionTypes = new Set(["Section", "SectionHeader", "SectionFooter"]);
const virtualTypes = new Set(["Virtualize", "VirtualizeItem"]);
const swipeTypes = new Set(["SwipeView", "LeftItems", "RightItems"]);

// What a List shows, one after the other: its rows, the header, rows and footer of its sections (Section.cs), and the rows of a Virtualize
// (Virtualize.cs) that C# has sent, with a place for the others.
function listItems(node) {
    return node.children
        .filter((child) => !isEmptyPart(child) && child.type !== "Spacer")
        .flatMap((child) => {
            if (child.type === "Section") {
                return isVisible(child) ? listItems(child) : [];
            }
            return child.type === "Virtualize"
                ? [child.element.missingAbove, ...child.children.map(rowOf), child.element.missingBelow]
                : [rowOf(child)];
        });
}

// The first rows of a List's sections below the first one. Rows between two Sections are a section of their own.
function sectionStarts(list) {
    const sections = [];
    let isInSection = true;
    for (const child of list.children) {
        const rows = listItems({ children: [child] }).filter(isShown);
        if (child.type !== "Section" && !isInSection) {
            sections.at(-1).push(...rows);
        } else if (rows.length > 0) {
            sections.push(rows);
            isInSection = child.type === "Section";
        }
    }
    return new Set(sections.slice(1).map((rows) => rows[0]));
}

function rowOf(node) {
    const row = node.type === "VirtualizeItem" ? onlyControl(node) : node;
    return row.type === "SwipeView" ? onlyControl(row) : row;
}

// Of an item of a Virtualize or of a SwipeView. One control is the row itself, with its place and its background. Several are a stack.
function onlyControl(node) {
    const controls = node.children.filter(isShown);
    return controls.length === 1 ? controls[0] : node;
}

// Of all the items of a Virtualize: "1001-1020,1-1000".
function itemIds(node) {
    const ranges = attribute(node, "ItemIds") ?? "";
    if (node.idRanges !== ranges) {
        node.idRanges = ranges;
        node.ids = ranges.split(",").filter(Boolean).flatMap((range) => {
            const [first, last = first] = range.split("-").map(Number);
            return Array.from({ length: last - first + 1 }, (_, index) => first + index);
        });
    }
    return node.ids;
}

function virtualLists(node) {
    return node.children.flatMap((child) => (child.type === "Virtualize" ? [child] : child.type === "Section" && isVisible(child) ? virtualLists(child) : []));
}

// Where the rows of a Virtualize in a List are, also those that C# hasn't sent, which count as high as the others are on average. Null while
// none is on the screen.
function measureRows(node, list) {
    const ids = itemIds(node);
    const firstIndex = node.children.length === 0 ? 0 : ids.indexOf(Number(attribute(node.children[0], "ItemId")));
    const rows = node.children.map(rowOf).map((row) => row.wrapper ?? row.element);
    const boxes = rows.map((row) => row.getBoundingClientRect());
    if (rows.length === 0 || !(boxes.at(-1).bottom > boxes[0].top)) {
        return null;
    }
    const gap = parseFloat(getComputedStyle(list.element).rowGap) || 0;
    const step = (boxes.at(-1).bottom + gap - boxes[0].top) / rows.length;
    const indexAt = (y) => {
        if (y < boxes[0].top) {
            return firstIndex - Math.ceil((boxes[0].top - y) / step);
        }
        const index = boxes.findIndex((box) => y < box.bottom + gap);
        return index >= 0 ? firstIndex + index : firstIndex + rows.length + Math.floor((y - boxes.at(-1).bottom - gap) / step);
    };
    return { ids, firstIndex, rows, boxes, gap, step, indexAt };
}

function placeMissingRows(list) {
    for (const node of virtualLists(list)) {
        const measured = measureRows(node, list);
        const above = measured?.firstIndex ?? 0;
        const below = measured ? measured.ids.length - above - measured.rows.length : 0;
        for (const [missing, count] of [[node.element.missingAbove, above], [node.element.missingBelow, below]]) {
            missing.element.hidden = count === 0;
            missing.element.style.height = count === 0 ? "" : `${count * measured.step - measured.gap}px`;
        }
    }
}

// Once the user has scrolled, a List with a Virtualize holds on to the row in its middle, as the watches do.
function holdRow(list) {
    const { held, element: area } = list;
    if (held && area.scrollTop > 0 && held.row.isConnected) {
        area.scrollTop += held.row.getBoundingClientRect().top - held.top;
    }
}

// How long it takes to scroll to what C# asks for, and how long that waits for the rows of a Virtualize that C# hasn't sent, in milliseconds.
const scrollTime = 500;
const rowsTime = 1500;

function scrollingElement(node, className) {
    const area = element("div", className);
    area.onscroll = () => noteEnd(node);
    // The user takes over.
    area.onwheel = () => node.goal?.end();
    area.onpointerdown = () => node.goal?.end();
    return area;
}

// How far it is scrolled from its start, how much of it one sees, and how long it is.
function scrollOf(area) {
    if (area.type === "HorizontalScrollView") {
        const { scrollLeft, clientWidth, scrollWidth } = area.element.scrolled;
        return { offset: Math.abs(scrollLeft), shown: clientWidth, length: scrollWidth };
    }
    const { scrollTop, clientHeight, scrollHeight } = area.element;
    return { offset: scrollTop, shown: clientHeight, length: scrollHeight };
}

function scrollFurther(area, distance) {
    if (area.type === "HorizontalScrollView") {
        area.element.scrolled.scrollLeft += isRightToLeft(area) ? -distance : distance;
    } else {
        area.element.scrollTop += distance;
    }
}

function noteEnd(node) {
    const { offset, shown, length } = scrollOf(node);
    node.isAtEnd = offset + shown >= length - 1;
}

// A List or ScrollView with StartsAtEnd stays at its end while its content comes or grows, until it is scrolled away.
function stayAtEnd(node) {
    if (scrollingTypes.has(node.type) && attribute(node, "StartsAtEnd") === "true" && node.isAtEnd !== false && !node.goal) {
        scrollFurther(node, scrollOf(node).length);
    }
}

// What a page scrolls to (ScrollRequests.cs), such as "3 true Row 12 Center" in the ScrollTo of a List or "3 true Center" in the ScrollIntoView of
// a control. C# hears when it is there, at once where nothing scrolls. In the inspector the app's own watch tells it. A control in a horizontal
// ScrollView needs that on the screen too.
function scrollAsAsked(page) {
    for (const node of [...descendants(page)]) {
        for (const [name, answer] of [["ScrollTo", "scrolledto"], ["ScrollIntoView", "scrolledintoview"]]) {
            const request = attribute(node, name);
            if (request === null || node.lastRequests?.[name] === request || root.element.animate === undefined) {
                continue;
            }
            node.lastRequests = { ...node.lastRequests, [name]: request };
            const [id, isAnimated, ...place] = request.split(" ");
            const areas = areasAround(name === "ScrollTo" ? node : node.parent, node);
            let left = areas.length;
            const tellWhenAllAreThere = () => {
                if (left <= 0 && !isInspector) {
                    send(node, answer, id);
                }
            };
            tellWhenAllAreThere();
            areas.forEach((area, index) => {
                const goal = index === 0
                    ? { node, part: name === "ScrollTo" ? place[0] : "Control", number: Number(place[1]), position: place.at(-1) }
                    : { node: areas[index - 1], part: "Control", position: "MakeVisible" };
                goal.end = () => {
                    if (area.goal === goal) {
                        area.goal = null;
                        area.element.style.scrollSnapType = "";
                    }
                    left--;
                    tellWhenAllAreThere();
                };
                area.goal?.end();
                area.goal = goal;
                area.element.style.scrollSnapType = "none";
                scrollTo(area, goal, isAnimated === "true" && !isMotionReduced);
            });
        }
    }
}

// What a control is in that scrolls: horizontal ScrollViews, and then a List or ScrollView, or its page that is too high.
function areasAround(node, asked) {
    if (!node || node.type === "Page" || node.type === "Tab") {
        return node?.overflow ? [node.overflow] : [];
    }
    if (!scrollingTypes.has(node.type)) {
        return areasAround(node.parent, asked);
    }
    return node.type === "HorizontalScrollView" && node !== asked ? [node, ...areasAround(node.parent, asked)] : [node];
}

// Goes by what is left in each frame, as the way there changes when rows come. From far away it jumps the first part, as on the watches.
function scrollTo(area, goal, isAnimated) {
    const start = performance.now();
    let done = 0;
    const move = () => {
        if (area.goal !== goal) {
            return;
        }
        const time = performance.now() - start;
        const progress = isAnimated ? Math.min(time / scrollTime, 1) : 1;
        const eased = progress * progress * (3 - 2 * progress);
        straightenRows(area);
        const { distance, isThere } = wayTo(area, goal);
        const { shown } = scrollOf(area);
        const jump = Math.abs(distance) > 3 * shown ? distance - Math.sign(distance) * shown : 0;
        scrollFurther(area, progress === 1 ? distance : jump + ((distance - jump) * (eased - done)) / (1 - done));
        done = eased;
        if (area.type === "List") {
            bendRows(area);
        }
        if (progress === 1 && ((isThere && Math.abs(distance) < 1) || time > scrollTime + rowsTime)) {
            noteEnd(area);
            goal.end();
        } else {
            requestAnimationFrame(move);
        }
    };
    move();
}

// How far the area has to scroll down, or to its end, so that the goal is where C# wants it, but no further than it goes, and whether that isn't only a guess.
function wayTo(area, goal) {
    const { offset, shown, length } = scrollOf(area);
    const [toStart, toEnd] = [-offset, Math.max(length - shown - offset, 0)];
    if (goal.part === "Start" || goal.part === "End") {
        return { distance: goal.part === "Start" ? toStart : toEnd, isThere: true };
    }
    const place = placeOfGoal(area, goal);
    if (!place) {
        return { distance: 0, isThere: true };
    }
    // Where the first and the last row are at the ends. On Wear OS none of a button is cut off there.
    const isSideways = area.type === "HorizontalScrollView";
    const scrolled = isSideways ? area.element.scrolled : area.element;
    const box = placeOn(area, scrolled.getBoundingClientRect());
    const style = getComputedStyle(scrolled);
    const least = platform === "wearos" && !isSideways ? 0.23 * box.height : 0;
    const beforeTop = place.top - box.top - Math.max(parseFloat(isSideways ? style.paddingInlineStart : style.paddingTop), least);
    const belowEnd = place.top + place.height - box.top - box.height + Math.max(parseFloat(isSideways ? style.paddingInlineEnd : style.paddingBottom), least);
    const distances = {
        Start: beforeTop,
        Center: place.top + place.height / 2 - box.top - box.height / 2,
        End: belowEnd,
        MakeVisible: beforeTop < 0 || beforeTop < belowEnd ? beforeTop : Math.max(belowEnd, 0),
    };
    return { distance: Math.min(Math.max(distances[goal.position], toStart), toEnd), isThere: place.isThere };
}

// Null when it isn't on the page.
function placeOfGoal(area, { node, part, number }) {
    if (part === "Item") {
        const index = itemIds(node).indexOf(number);
        return index < 0 ? null : placeOfItem(area, node, index);
    }
    if (part === "Row") {
        const rows = numberedRows(area);
        const row = rows[Math.min(number, rows.length - 1)];
        return row ? placeOfItem(area, row.node, row.index) : null;
    }
    let control = node;
    while (area.type === "List" && control !== area && !isInList(control)) {
        control = control.parent;
    }
    return placeOf(area, control);
}

// Without the title, the toolbar, and the headers and footers.
function numberedRows(node) {
    return node.children
        .filter((child) => isShown(child) && !["#text", "Spacer", "SectionHeader", "SectionFooter"].includes(child.type))
        .flatMap((child) => {
            if (child.type === "Section") {
                return numberedRows(child);
            }
            return child.type === "Virtualize" ? itemIds(child).map((_, index) => ({ node: child, index })) : [{ node: rowOf(child) }];
        });
}

function placeOf(area, node) {
    const box = boxOf(node).getBoundingClientRect();
    return nodes.has(node.id) && box.height > 0 ? { ...placeOn(area, box), isThere: true } : null;
}

// Where a box is on the way that the area scrolls. The top of a horizontal one is where its content starts.
function placeOn(area, box) {
    if (area.type !== "HorizontalScrollView") {
        return { top: box.top, height: box.height };
    }
    return { top: isRightToLeft(area) ? -box.right : box.left, height: box.width };
}

// Of one of a Virtualize's rows, which count as high as the others are on average until C# has sent them, or of another control.
function placeOfItem(area, node, index) {
    if (index === undefined) {
        return placeOf(area, node);
    }
    const row = node.children.find((child) => Number(attribute(child, "ItemId")) === itemIds(node)[index]);
    const measured = row ? null : measureRows(node, area);
    if (!measured) {
        return row ? placeOf(area, rowOf(row)) : null;
    }
    const { firstIndex, boxes, gap, step } = measured;
    const top = index < firstIndex ? boxes[0].top - (firstIndex - index) * step : boxes.at(-1).bottom + gap + (index - firstIndex - boxes.length) * step;
    return { top, height: step - gap, isThere: false };
}

// Tells C# which of the rows are on the screen, so that it sends the ones around them.
function followVirtualRows(list) {
    const virtual = virtualLists(list);
    if (virtual.length === 0) {
        return;
    }
    const area = list.element.getBoundingClientRect();
    list.held = null;
    for (const node of virtual) {
        const measured = measureRows(node, list);
        if (!measured) {
            continue;
        }
        tellShownRows(node, Math.max(measured.indexAt(area.top), 0), Math.min(measured.indexAt(area.bottom), measured.ids.length - 1));
        const middle = measured.boxes.findIndex((box) => box.top <= area.top + area.height / 2 && box.bottom + measured.gap > area.top + area.height / 2);
        if (middle >= 0) {
            list.held = { row: measured.rows[middle], top: measured.boxes[middle].top };
        }
    }
}

// The inspector's app has the rows that its own watch shows.
function tellShownRows(node, first, last) {
    const shown = `${node.idRanges} ${first} ${last}`;
    if (isInspector || first > last || node.toldRows === shown) {
        return;
    }
    node.toldRows = shown;
    send(node, "range", `${first} ${last}`);
}

// A List's rows on Wear OS get smaller and fainter towards the top and bottom of the screen, and closer to each other, as Material draws them
// there (ResponsiveTransformationSpec, which the host's Controls.kt uses). Everything here measures them without it.
function bendRows(list) {
    const { element: area } = list;
    const height = area.clientHeight;
    if (platform !== "wearos" || isMotionReduced || !height || attribute(list, "Style") === "Plain") {
        return;
    }
    const rows = [...area.children]
        .filter((row) => row.offsetHeight > 0 && !row.matches(".missing-rows, .edge-button, .refresh-indicator"))
        .map((row) => ({ row, top: row.offsetTop - area.offsetTop - area.scrollTop, height: row.offsetHeight }));
    if (rows.length === 0) {
        return;
    }
    // What stays in its place is at the top of a list that is at its top, and at the bottom of one that is at its end.
    const end = area.scrollHeight - height;
    const heldAt = end > 0 ? (height * area.scrollTop) / end : 0;
    const rowAtHeld = rows.findIndex((row) => row.top + row.height > heldAt);
    const heldIndex = rowAtHeld < 0 ? rows.length - 1 : rowAtHeld;
    const held = rows[heldIndex];
    const heldPart = Math.min(Math.max(heldAt - held.top, 0), held.height);
    held.look = lookAtEdge(held.top, held.height, height);
    held.shownTop = held.top + heldPart * (1 - held.look.scale);
    for (let index = heldIndex + 1; index < rows.length; index++) {
        const [above, row] = [rows[index - 1], rows[index]];
        row.shownTop = above.shownTop + above.height * above.look.scale + row.top - above.top - above.height;
        row.look = lookAtEdge(row.shownTop, row.height, height);
    }
    for (let index = heldIndex - 1; index >= 0; index--) {
        const [row, below] = [rows[index], rows[index + 1]];
        const bottom = below.shownTop - (below.top - row.top - row.height);
        row.look = lookAtEdge(bottom - row.height, row.height, height);
        row.shownTop = bottom - row.height * row.look.scale;
    }
    list.bentRows = rows.map(({ row }) => row);
    for (const { row, top, height: rowHeight, shownTop, look } of rows) {
        row.style.scale = look.scale;
        row.style.translate = `0 ${shownTop - top - (rowHeight * (1 - look.scale)) / 2}px`;
        row.style.filter = look.opacity < 1 ? `opacity(${look.opacity})` : "";
    }
}

function straightenRows(list) {
    for (const { style } of list.bentRows ?? []) {
        style.scale = "";
        style.translate = "";
        style.filter = "";
    }
    list.bentRows = [];
}

// Material's numbers for a screen of 192 dp and of 240 dp, and what is between them for one between them. All but the scale are parts of the
// screen's height. The area at the edge where a row changes is larger for a higher row.
function lookAtEdge(top, rowHeight, height) {
    const partOf = (value, from, to) => Math.min(Math.max((value - from) / (to - from), 0), 1);
    const between = (from, to, part) => from + (to - from) * part;
    const forScreen = (small, large) => between(small, large, partOf(height, 192, 240));
    const rowPart = rowHeight / height;
    const highness = partOf(rowPart, forScreen(0.2, 0.15), forScreen(0.6, 0.45));
    const area = Math.min(between(forScreen(0.35, 0.4), forScreen(0.55, 0.6), highness), (1 + rowPart) / 2);
    const progress = partOf(Math.min(top + rowHeight, height - top) / height, 0, area);
    // Nearly Material's CubicBezierEasing(0.3, 0, 0.7, 1).
    const eased = progress * progress * (3 - 2 * progress);
    return { scale: between(forScreen(0.7, 0.6), 1, eased), opacity: between(0.5, 1, eased) };
}

// A section's header or footer, or a SwipeView, whose controls are all gone.
function isEmptyPart(node) {
    return (node.type === "SectionHeader" || node.type === "SectionFooter" || node.type === "SwipeView") && !node.children.some(isShown);
}

// Once it has its place, as with a Chart. The view gets what its composable has on the watch (WatchiousNativeView).
function drawNativeView(node) {
    const { element: target } = node;
    const partOf = (part) => ({
        id: part.id,
        name: attribute(part, "PartName"),
        attribute: (name) => attribute(part, `Native.${name}`),
        color: (name) => contentColor(attribute(part, `Native.${name}`)),
        send: (name, value) => send(part, `Native.${name}`, value),
    });
    const { offsetWidth: width = 0, offsetHeight: height = 0 } = target;
    target.showNativeView({
        ...partOf(node),
        parts: node.children.filter((child) => child.type === "NativePart").map(partOf),
        isEnabled: isEnabled(node),
        isDimmed: isWithoutFills(),
        fillsScreen: target.classList.contains("fills-screen"),
        width,
        height,
        // Of the watch on the page, which the zoom of the page changes.
        scale: (target.getBoundingClientRect().width || width) / (width || 1),
    });
}

// Of a NativeView, how many there are of each: "Pin ×3".
function nativeParts(node) {
    const names = node.children.filter((child) => child.type === "NativePart").map((part) => attribute(part, "PartName") ?? "");
    return [...new Set(names)].map((name) => {
        const count = names.filter((other) => other === name).length;
        return count === 1 ? name : `${name} ×${count}`;
    });
}

const placelessTypes = new Set(["ToolbarItem", "MissingRows", "LeftItems", "RightItems", "NativePart"]);

function isShown(node) {
    return isVisible(node) && !node.type.startsWith("Wear.") && !(platform === "wearos" && node.type.startsWith("Apple.")) && !placelessTypes.has(node.type) && !isEmptyPart(node);
}

// Whether it is the List's row itself, and not a part of one.
function isInList(node) {
    const { parent } = node;
    return parent?.type === "List"
        || ((parent?.type === "Section" || parent?.type === "Virtualize") && isInList(parent))
        || ((parent?.type === "VirtualizeItem" || parent?.type === "SwipeView") && onlyControl(parent) === node && isInList(parent));
}

// The space above each control of a column on an Apple Watch, where SwiftUI chooses it by what is above and below: none between two texts,
// and the less between a text and something else the smaller the text is.
function spaceOut(node) {
    if (!isColumn(node)) {
        return;
    }
    const isGrid = node.type === "Grid";
    const isSpaced = attribute(node, isGrid ? "RowSpacing" : "Spacing") !== null;
    const rows = isGrid ? gridRows(node).map((row) => (row.type === "GridRow" ? gridCells(row) : [row])) : columnOf(node).map((child) => [child]);
    rows.forEach((row, index) => {
        const above = rows[index - 1];
        const hasCells = (cells) => isGrid && cells[0].parent.type === "GridRow";
        const neighbors = !above || isSpaced ? [] : above.flatMap((upper, column) => (hasCells(above) && hasCells(row) ? row.slice(column, column + 1) : row)
            .map((lower) => [upper, lower]));
        const gaps = new Set(neighbors.flatMap(([upper, lower]) => edges(upper, true).flatMap((above) => edges(lower, false).map((below) => gapBetween(above, below)))));
        const gap = gaps.size > 1 ? `max(${[...gaps].join(", ")})` : [...gaps][0] ?? "0px";
        row.forEach((cell) => cell.element.style.setProperty("--gap-above", gap));
    });
}

// Whether it lays its controls out below each other itself: in a List that is the List's part.
function isColumn(node) {
    switch (node.type) {
        case "VStack":
        case "DigitalCrownRotation":
        case "Grid":
        case "Card":
            return true;
        case "Section":
        case "Virtualize":
            return !isInList(node);
        case "VirtualizeItem":
            return onlyControl(node) === node;
        case "SwipeView":
            return onlyControl(node) === node || !isInList(node);
        default:
            return false;
    }
}

function columnOf(node) {
    const shown = node.children.filter((child) => child.type !== "#text" && isShown(child));
    return node.type === "Virtualize" ? shown.map(onlyControl) : shown;
}

// What of a control meets the one below or above it: a text by its size, or something else. A stack has all that its controls have.
function edges(node, isUpper) {
    const side = isUpper ? 3 : 1;
    if (thickness(node, "Margin")[side] !== 0 || (paddedTypes.has(node.type) && thickness(node, "Padding")[side] !== 0)) {
        return ["other"];
    }
    switch (node.type) {
        case "Label": {
            const fontSize = attribute(node, "FontSize");
            return [{ size: fontSize === null ? `var(--text-${labelSizes[attribute(node, "Style") ?? "Body"]})` : `${ownTextSizeOnWatch(Number(fontSize))}px` }];
        }
        case "Image":
            return attribute(node, "Icon") === null ? ["other"] : [{ size: "var(--text-17)" }];
        case "Toggle":
            return isUpper ? [{ size: "var(--text-17)" }] : ["other"];
        case "Stepper":
            return isUpper ? ["other"] : ["stepper"];
        default: {
            const parts = stackTypes.has(node.type) || rowsAcrossTypes.has(node.type) || node.type === "ViewThatFits" || node.type === "SectionHeader" || node.type === "SectionFooter"
                ? columnOf(node).flatMap((child) => edges(child, isUpper)) : [];
            return parts.length > 0 ? parts : ["other"];
        }
    }
}

function gapBetween(upper, lower) {
    if (upper.size && lower.size) {
        return "0px";
    }
    if (lower === "stepper") {
        return "calc(var(--control-gap) + 8px)";
    }
    return upper.size ? `calc(1px + 0.243 * ${upper.size})` : lower.size ? `calc(0.24 * ${lower.size})` : "var(--control-gap)";
}

// The sizes of the text styles (TextStyle.cs) in preview.css.
const labelSizes = { Body: 17, Display: 40, LargeTitle: 30, Title: 20, Headline: 17, Caption: 16, Footnote: 14, LargeNumeral: 50, Numeral: 40, SmallNumeral: 30 };

// A control's HorizontalOptions and VerticalOptions (MAUI's LayoutOptions, see LayoutOptions.cs), with the hosts' rules.
// A stack ignores its children's options along its own direction, and places a child within its own width; a page that
// doesn't scroll puts a control with VerticalOptions in a slot (render's Page). Fill stretches only what stretches by
// itself (a stack, a Button, Toggle, TextField or Editor; a ProgressView always spans the width) and centers anything else.
function placeByOptions(node) {
    const style = node.element?.style;
    if (!style || node.type === "#text") {
        return;
    }
    node.element.classList.toggle("adapting", adaptsToHeight(node));
    const isInRow = isPlacedInRow(node);
    const isInOverlay = node.parent?.type === "ZStack";
    const isBesideSpacer = isInRow && node.parent.children.some((child) => child.type === "Spacer");
    const horizontal = attribute(node, "HorizontalOptions");
    const keepsOwnWidth = keepWidthOptions.includes(horizontal);
    if (isInOverlay || isGridCell(node)) {
        const stretches = stretchingTypes.has(node.type) || stackTypes.has(node.type);
        style.justifySelf = flexAlignment(horizontal, false);
        style.alignSelf = isInOverlay && fillsHeight(node) ? "stretch" : flexAlignment(attribute(node, "VerticalOptions"), false);
        style.width = stretches && (keepsOwnWidth || (isInOverlay && !stretchesAcrossOverlay(node))) ? "auto" : "";
        if (isPictureAcrossWidth(node) || (drawnTypes.has(node.type) && horizontal === "Fill")) {
            style.width = "calc(100% - var(--margin-width))";
        }
        if (node.type === "ZStack" || node.type === "ViewThatFits" || node.type === "Label") {
            placeContent(node, horizontal === "Fill");
        }
        return;
    }
    if (isInRow) {
        // Fill centers too: no control stretches vertically.
        style.alignSelf = fillsHeight(node) ? "stretch" : flexAlignment(attribute(node, "VerticalOptions"), false);
    } else {
        style.alignSelf = flexAlignment(horizontal, stretchingTypes.has(node.type) || stackTypes.has(node.type));
    }
    style.flex = "";
    if (stackTypes.has(node.type)) {
        // A stack spans the width unless it is in a row or keeps its own width; then it is as wide as its widest child,
        // unless a child stretches across it, and in a row it gets the width its siblings leave.
        const hasStretchingChild = !isBesideSpacer && node.children.some(stretchesAcrossStack);
        style.width = (isInRow || keepsOwnWidth) && !hasStretchingChild ? "auto" : "";
        style.flex = isInRow && hasStretchingChild ? "1 1 0" : "";
        style.minWidth = isInRow && hasStretchingChild ? "0" : "";
    } else {
        style.width = (keepsOwnWidth || keepsCompactWidth(node)) && !isInRow && stretchingTypes.has(node.type) ? "auto" : "";
        const spansRow = isInRow && fillsRow(node) && !(isBesideSpacer && (stretchingTypes.has(node.type) || node.type === "IconButton"));
        // An IconButton keeps its circle: the element around it takes the space (render's HStack).
        style.flex = spansRow && node.type !== "IconButton" ? "1 1 0" : "";
        style.minWidth = spansRow && node.type !== "IconButton" ? "0" : "";
        if (node.type === "IconButton" && isInRow && node.wrapper) {
            node.wrapper.style.display = spansRow ? "" : "contents";
        }
        if (isPictureAcrossWidth(node) || (rowsAcrossTypes.has(node.type) && !isInRow && fillsRow(node))
            || (drawnTypes.has(node.type) && horizontal === "Fill" && !isInRow)) {
            style.width = "calc(100% - var(--margin-width))";
        }
        placeContent(node, false);
    }
    if (node.parent?.type === "HorizontalScrollView") {
        // As wide as it wants, but no wider than what one sees of the view, which is what a bar without a width of its own gets.
        style.width = takesAnyWidth(node) ? "calc(100% - var(--margin-width))" : "auto";
        style.flex = "none";
        style.minWidth = "";
    }
    node.element.classList.toggle("shares-row", isInRow && style.flex === "" && !ownSizeTypes.has(node.type) && attribute(node, "WidthRequest") === null);
    // As much of the height as the others leave. The page has a slot for one that asks for it by its options.
    const fillsSlot = (node.type === "ZStack" || node.type === "Chart" || drawnTypes.has(node.type)) && (node.parent?.type === "Page" || node.parent?.type === "Tab") && attribute(node, "VerticalOptions") === "Fill";
    if (!isInRow && ((fillsHeight(node) && heightTypes.has(node.parent?.type)) || fillsSlot)) {
        style.flex = "1 1 0";
    }
}

function placeContent(node, fillsWidth) {
    if (node.type === "Label") {
        alignText(node);
        node.element.classList.toggle("spanning", !isPlacedInRow(node) && spansWidth(node));
    } else if (node.type === "ViewThatFits") {
        node.element.classList.toggle("spanning", node.children.some((child) => stretchesAcrossStack(child) || attribute(child, "HorizontalOptions") !== null));
    } else if (node.type === "ZStack" && (fillsWidth || fillsRow(node))) {
        node.element.style.width = "calc(100% - var(--margin-width))";
    }
}

// Whether it gets lower before the page scrolls: a picture without a height of its own does, and so do the stacks around it. (So does a
// NativeView, whose place here is as low as that already.)
function adaptsToHeight(node) {
    return isVisible(node) && attribute(node, "HeightRequest") === null
        && ((node.type === "Image" && iconGlyph(node) === null) || (columnTypes.has(node.type) && node.children.some(adaptsToHeight)));
}

// What a ViewThatFits shows is where it is itself.
function isPlacedInRow(node) {
    return node.parent?.type === "ViewThatFits" ? isPlacedInRow(node.parent)
        : rowTypes.has(node.parent?.type) || (node.parent?.type === "GridRow" && node.parent.parent?.type !== "Grid");
}

// And not in a HorizontalScrollView, in which each control is as wide as it wants.
function isInStackRow(node) {
    for (let parent = node.parent; parent; parent = parent.parent) {
        if (parent.type === "HorizontalScrollView") {
            return false;
        }
    }
    return isPlacedInRow(node) && ["HStack", "GridRow", "ViewThatFits"].includes(node.parent.type);
}

function isGridCell(node) {
    return node.parent?.type === "Grid" || (node.parent?.type === "GridRow" && node.parent.parent?.type === "Grid");
}

function gridCells(row) {
    return row.children.filter((cell) => cell.type !== "#text" && isShown(cell));
}

function gridRows(grid) {
    return gridCells(grid).filter((row) => row.type !== "GridRow" || gridCells(row).length > 0);
}

// "Auto 1* 2* 80" (Grid.cs) in CSS. A share is never so small that a word breaks beside a long text in an Auto column.
function gridColumns(node) {
    const defined = (attribute(node, "ColumnDefinitions") ?? "").split(" ").filter(Boolean);
    const count = Math.max(defined.length, ...gridRows(node).map((row) => (row.type === "GridRow" ? gridCells(row).length : 0)));
    return Array.from({ length: count }, (_, index) => {
        const column = defined[index] ?? "Auto";
        return column === "Auto" ? "auto" : column.endsWith("*") ? `minmax(min-content, ${column.slice(0, -1)}fr)` : `${column}px`;
    }).join(" ");
}

// Whether a Spacer in it makes it as high as it can be.
function fillsHeight(node) {
    if (!isVisible(node) || attribute(node, "HeightRequest") !== null) {
        return false;
    }
    if (node.type === "VStack" || node.type === "DigitalCrownRotation") {
        return node.children.some((child) => child.type === "Spacer" || fillsHeight(child));
    }
    return (node.type === "HStack" || node.type === "ZStack" || node.type === "ViewThatFits") && node.children.some(fillsHeight);
}

// Shows the first child whose own size fits the space there is, else the last one.
function showWhatFits(node) {
    const children = node.children.filter((child) => child.type !== "#text" && isShown(child));
    const target = node.element;
    const axes = attribute(node, "Axes") ?? "Horizontal, Vertical";
    const show = (shown) => children.forEach((child) => child.element.classList.toggle("not-fitting", child !== shown));
    // The stacks around it, too, may take the space that is left.
    const around = [];
    for (let parent = node.parent; parent && !contentTypes.has(parent.type); parent = parent.parent) {
        around.push(parent.element);
    }
    // A Grid's column is as wide as the first, the widest one, wants, if there is room.
    show(isGridCell(node) ? children[0] : null);
    target.classList.toggle("measured", true);
    around.forEach((stack) => stack.classList?.toggle("around-measured", true));
    const space = target.getBoundingClientRect();
    target.classList.toggle("measured", false);
    around.forEach((stack) => stack.classList?.toggle("around-measured", false));
    const hasEndlessHeight = attribute(node, "HeightRequest") === null && isWhereHeightIsEndless(node);
    // Not <=, as only a browser measures (PreviewGoldenTests doesn't).
    const fits = (child) => {
        show(child);
        const element = child.element;
        element.classList.toggle("as-ideal", axes.includes("Horizontal"));
        element.classList.toggle("as-wide-as-space", !axes.includes("Horizontal"));
        element.style.setProperty("--space-width", `${space.width}px`);
        const size = element.getBoundingClientRect();
        element.classList.toggle("as-ideal", false);
        element.classList.toggle("as-wide-as-space", false);
        const isTooWide = axes.includes("Horizontal") && size.width > space.width + 0.5;
        const isTooHigh = axes.includes("Vertical") && !hasEndlessHeight && size.height > space.height + 0.5;
        return (!isTooWide && !isTooHigh) || containsScrolling(child);
    };
    node.fitting = children.find(fits) ?? children.at(-1);
    show(node.fitting);
}

function isWhereHeightIsEndless(node) {
    const type = node.parent?.type;
    return type !== undefined && (type === "List" || type === "ScrollView" || type === "Grid" || Boolean(node.parent.overflow) || isWhereHeightIsEndless(node.parent));
}

const valueRoles = { ProgressView: "progressbar", Gauge: "meter", DigitalCrownRotation: "slider", Slider: "slider", Stepper: "spinbutton" };
document.fonts?.load("24px 'Material Icons Round'").then(fitPage);

// What depends on how much space everything takes, so only for the page on the screen.
function fitPage() {
    // As it has its place in the layout, not as it is drawn.
    watch.classList.add("measuring");
    [...nodes.values()].filter((node) => node.type === "List").forEach(straightenRows);
    // Measuring makes the content lower for a moment, and what scrolls would stay where that leaves it.
    const scrolled = [...watch.querySelectorAll(".list, .scroll-view, .horizontal-scroll > .hstack")]
        .filter((area) => area.scrollTop > 0 || area.scrollLeft !== 0)
        .map((area) => [area, area.scrollTop, area.scrollLeft]);
    const page = shownScreen();
    const horizontalViews = page ? [...descendants(page)].filter((node) => node.type === "HorizontalScrollView" && isVisible(node)) : [];
    horizontalViews.forEach(reachEdges);
    showOverflow(page, page?.overflow && !scrolls(page) && neededHeight(page) >= page.overflow.leastHeight);
    const lists = page ? [...descendants(page)].filter((node) => node.type === "List" && isVisible(node)) : [];
    lists.forEach(placeMissingRows);
    fitContent();
    lists.forEach(placeMissingRows);
    if (page && !page.overflow && !scrolls(page) && neededHeight(page) > shownWatch.height + 0.5) {
        showOverflow(page, true);
        fitContent();
        page.overflow.leastHeight = neededHeight(page);
    }
    horizontalViews.forEach(reachEdges);
    for (const [area, top, left] of scrolled) {
        area.scrollTop = top;
        area.scrollLeft = left;
    }
    lists.forEach(holdRow);
    if (page) {
        [...descendants(page)].forEach(stayAtEnd);
        scrollAsAsked(page);
        followFocus(page);
    }
    lists.forEach(followVirtualRows);
    showPlaceholders();
    watch.classList.remove("measuring");
    lists.forEach(bendRows);
}

// How far it is from a horizontal ScrollView to the edges of the screen, which its content goes on to while it scrolls. Not where something is
// beside it, cuts it off, or has a background that it would go beyond.
function reachEdges(node) {
    const { style } = node.element;
    const box = node.element.getBoundingClientRect();
    const screen = root.element.getBoundingClientRect();
    const [left, right] = reachesEdges(node) ? [box.left - screen.left, screen.right - box.right].map((side) => Math.max(Math.floor(side), 0)) : [0, 0];
    const isMirrored = isRightToLeft(node);
    style.setProperty("--reach-start", `${isMirrored ? right : left}px`);
    style.setProperty("--reach-end", `${isMirrored ? left : right}px`);
    style.setProperty("--shown-width", `${box.width}px`);
}

function reachesEdges(node) {
    if (attribute(node, "WidthRequest") !== null || keepWidthOptions.includes(attribute(node, "HorizontalOptions")) || attribute(node, "Background") !== null) {
        return false;
    }
    let around = node.parent;
    while (around && !contentTypes.has(around.type)) {
        if (!(columnTypes.has(around.type) || around.type === "List" || around.type === "ScrollView") || attribute(around, "Background") !== null) {
            return false;
        }
        around = around.parent;
    }
    return true;
}

// The elements with a text in a control that is a placeholder: each line of them is a block (preview.css).
function showPlaceholders() {
    const texts = new Set([...watch.querySelectorAll(":is(.placeholder, .placeholder *):not(.icon, .chevron)")]
        .filter((part) => [...part.childNodes].some((child) => child.nodeType === Node.TEXT_NODE && child.data.trim() !== "")));
    for (const text of watch.querySelectorAll(".text-block")) {
        text.classList.toggle("text-block", texts.has(text));
    }
    texts.forEach((text) => text.classList.add("text-block"));
}

// A page or a tab without a List, ScrollView or TabView shows what is in it as it is where that fits, otherwise in a ScrollView, as the
// hosts do (PageHeight.kt, PageHeight.swift). It scrolls until its content gets lower than what was too high.
function showOverflow(page, isTooHigh) {
    if (!page || Boolean(page.overflow) === Boolean(isTooHigh)) {
        return;
    }
    page.overflow = null;
    if (isTooHigh) {
        page.overflow = newNode(-4, "ScrollView", null);
        page.overflow.element = scrollingElement(page.overflow, "scroll-view too-high");
        page.overflow.parent = page;
        page.overflow.children = page.children;
    }
    render(page);
    showAroundPage(pages([...nodes.values()].find((node) => node.type === "NavigationStack")).at(-1));
}

// With pictures as small as they may get before the page scrolls.
function neededHeight(page) {
    page.element.classList.toggle("as-high-as-needed", true);
    const { height } = page.element.getBoundingClientRect();
    page.element.classList.toggle("as-high-as-needed", false);
    return height;
}

function fitContent() {
    for (const text of smallerTexts) {
        text.style.fontSize = "";
    }
    smallerTexts.clear();
    const choices = [...nodes.values()].filter((node) => node.type === "ViewThatFits");
    const fit = () => {
        choices.forEach(showWhatFits);
        if (platform === "wearos") {
            fitScreen();
        }
    };
    fit();
    if (platform === "wearos" && choices.length > 0) {
        // What it shows can be too wide for the round screen.
        fit();
    }
    const hasMovedValues = placeValues();
    watch.querySelectorAll(".watchos .card-heading").forEach(placeTime);
    keepWordsWhole();
    watch.querySelectorAll(".stepper-value, .watchos .gauge-value").forEach(fitNumber);
    if (hasMovedValues || smallerTexts.size > 0) {
        fit();
    }
}

// The value of a labelled row is beside the label, or below it where a word of one of them is wider than its share of the width: half of it,
// unless the other one needs less (LabeledRow in both hosts).
function placeValues() {
    const rows = [...watch.querySelectorAll(platform === "watchos" ? ".labeled-content, .navigation-link > .texts:has(> .value)" : ".labeled-content")];
    let hasMoved = false;
    for (const row of rows) {
        const wasBelow = row.classList.contains("value-below");
        row.classList.remove("value-below");
        const style = getComputedStyle(row);
        const space = row.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight) - parseFloat(style.columnGap);
        const [label, value] = [...row.children].map((part) => ({ wanted: widthAs(part, "as-ideal"), word: longestWordWidth(part) }));
        const share = (part, other) => Math.max(space / 2, space - other.wanted);
        const isBelow = space > 0 && label.wanted + value.wanted > space && (label.word > share(label, value) || value.word > share(value, label));
        row.classList.toggle("value-below", isBelow);
        hasMoved ||= isBelow !== wasBelow;
    }
    return hasMoved;
}

// The texts that are smaller than their style.
const smallerTexts = new Set();

const textsInWatch = ".text:not(.one-line, .middle), .secondary-text, .value:not(:has(*)), .card-title, .card-subtitle, .toggle > span, .picker > span, "
    + ".dialog-title, .dialog-message, .wearos .page-title, .page-title.large";

// A text with a word that is wider than its line, or with more lines than it may have, is smaller, as in both hosts (WatchText.kt,
// WholeWords.swift). One for which 12 isn't small enough, such as a web address, keeps its size.
function keepWordsWhole() {
    const smallest = 12;
    // Texts beside each other share the width by how wide they are, so one that gets smaller gets less of it.
    for (let round = 0; round < 10; round++) {
        const texts = [...watch.querySelectorAll(textsInWatch)].map((text) => ({ text, width: text.getBoundingClientRect().width })).filter(({ width }) => width > 0);
        texts.forEach(({ text }) => text.classList.toggle("as-longest-word", true));
        const words = texts.map(({ text }) => text.getBoundingClientRect().width);
        texts.forEach(({ text }) => text.classList.toggle("as-longest-word", false));
        let hasChanged = false;
        texts.forEach(({ text, width }, index) => {
            const size = parseFloat(getComputedStyle(text).fontSize);
            const fitting = Math.floor((size * width * 2) / words[index]) / 2;
            if (words[index] > width + 0.05 && fitting >= smallest) {
                showSmaller(text, fitting);
                hasChanged = true;
            }
            hasChanged = (text.mayBeCut === false && showAllLines(text, smallest)) || hasChanged;
        });
        if (!hasChanged) {
            return;
        }
    }
}

function showAllLines(text, smallest) {
    // By most of a line: letters can reach a little over their own line.
    const isCut = () => text.scrollHeight - text.clientHeight > parseFloat(getComputedStyle(text).fontSize) / 2;
    if (!isCut()) {
        return false;
    }
    const shownSize = text.style.fontSize;
    for (let size = parseFloat(getComputedStyle(text).fontSize) - 0.5; size >= smallest; size -= 0.5) {
        text.style.fontSize = `${size}px`;
        if (!isCut()) {
            smallerTexts.add(text);
            return true;
        }
    }
    text.style.fontSize = shownSize;
    return false;
}

function showSmaller(text, size) {
    text.style.fontSize = `${size}px`;
    smallerTexts.add(text);
}

const containerTypes = new Set(["VStack", "HStack", "ZStack", "Grid", "ViewThatFits", "LabeledContent", "Card", "ScrollView", "HorizontalScrollView", "List", "TabView"]);

// What VoiceOver and TalkBack say on the watch (View.cs) for the browser's screen reader, and what a test finds the control by.
function applyAccessibility(node, target) {
    const description = attribute(node, "Description");
    if (attribute(node, "IsPlaceholder") === "true") {
        // Its content is made up. Only a Description can say that something loads.
        ["aria-description", "aria-valuenow", "aria-valuemin", "aria-valuemax"].forEach((name) => target.removeAttribute(name));
        setOrRemove(target, "role", description === null ? null : "img");
        setOrRemove(target, "aria-label", description);
        setOrRemove(target, "aria-hidden", description === null ? "true" : attribute(node, "IsAccessibilityHidden"));
        setOrRemove(target, "data-automation-id", attribute(node, "AutomationId"));
        return;
    }
    const valueRole = valueRoles[node.type];
    const role = attribute(node, "IsHeading") === "true" ? "heading"
        : valueRole ? valueRole
        : node.type === "Card" && node.events.has("click") ? "button"
        : node.events.has("tapped") && !buttonTypes.has(node.type) && !node.children.some(canBeUsed) ? "button"
        : description !== null && containerTypes.has(node.type) ? (canBeUsed(node) ? "group" : "img")
        : description !== null && node.type === "Image" ? "img"
        : null;
    const value = valueRole ? attribute(node, "Value") : null;
    const [minimumName, maximumName] = rangeNames[node.type] ?? ["From", "Through"];
    const shown = {
        "role": role,
        "aria-label": description ?? (valueRole ? attribute(node, "Text") : hasOnlyAnIcon(node) ? iconName(node) : null),
        "aria-description": attribute(node, "Hint"),
        "aria-hidden": attribute(node, "IsAccessibilityHidden"),
        "aria-valuenow": value,
        "aria-valuemin": value === null ? null : attribute(node, minimumName) ?? "0",
        "aria-valuemax": value === null ? null : attribute(node, maximumName) ?? "1",
        "data-automation-id": attribute(node, "AutomationId"),
    };
    for (const [name, text] of Object.entries(shown)) {
        setOrRemove(target, name, text);
    }
}

function setOrRemove(target, name, text) {
    if (text === null) {
        target.removeAttribute(name);
    } else {
        target.setAttribute(name, text);
    }
}

function hasOnlyAnIcon(node) {
    return node.type === "IconButton"
        || ((node.type === "Button" || node.type === "ToolbarItem") && !attribute(node, "Text") && !attribute(node, "SecondaryText"));
}

// Whether there is something in the control that a finger can do something with.
function canBeUsed(node) {
    return node.events.size > 0 || scrollingTypes.has(node.type) || node.children.some(canBeUsed);
}

// What every control has (View.cs), after placeByOptions, whose width a WidthRequest replaces. The controls on the screen's edges only
// have IsVisible.
function applyViewProperties(node) {
    const target = node.element;
    if (!target.style || node.type === "NavigationStack" || contentTypes.has(node.type) || node.type === "Dialog" || node === root) {
        return;
    }
    const style = target.style;
    target.classList.toggle("invisible", !isVisible(node));
    if (node.type.startsWith("Wear.") || node.type === "ToolbarItem" || node.type === "Spacer" || node.type === "GridRow" || node.type === "SwipeItem"
        || sectionTypes.has(node.type) || virtualTypes.has(node.type) || swipeTypes.has(node.type)) {
        return;
    }
    target.classList.toggle("listens", gestures.some((name) => node.events.has(name)));
    node.requiredTaps = Number(attribute(node, "NumberOfTapsRequired") ?? 1);
    target.classList.toggle("private", attribute(node, "IsPrivate") === "true");
    // A block for a page's whole List would be too large.
    target.classList.toggle("private-page", scrolls(node));
    const isPlaceholder = attribute(node, "IsPlaceholder") === "true";
    target.classList.toggle("placeholder", isPlaceholder);
    applyAccessibility(node, { Toggle: target.input, CheckBox: target.input, RadioButton: target.input, Picker: target.select, DatePicker: target.input, TimePicker: target.input }[node.type] ?? target);

    const [left, top, right, bottom] = thickness(node, "Margin");
    // Material keeps space for the finger above and below its small buttons.
    const touchSpace = platform === "wearos" && buttonTypes.has(node.type) && isCompact(node) ? 8 : 0;
    style.marginBlock = platform === "watchos" ? `calc(${top}px + var(--gap-above)) ${bottom}px` : `${top + touchSpace}px ${bottom + touchSpace}px`;
    style.marginInline = `${left}px ${right}px`;
    style.setProperty("--margin-width", `${left + right}px`);

    const width = attribute(node, "WidthRequest");
    const height = attribute(node, "HeightRequest");
    const minimumWidth = attribute(node, "MinimumWidthRequest");
    const minimumHeight = attribute(node, "MinimumHeightRequest");
    target.classList.toggle("sized", [width, height, minimumWidth, minimumHeight].some((size) => size !== null));
    if (width !== null) {
        style.width = `${width}px`;
        style.flex = "0 1 auto";
    }
    style.height = height === null ? "" : `${height}px`;
    if (height !== null && !isPlacedInRow(node)) {
        style.flex = "0 1 auto";
    }
    if (node.type === "IconButton" && (width === null) !== (height === null)) {
        // One side sets both.
        style.width = `${width ?? height}px`;
        style.height = style.width;
        style.flex = "0 0 auto";
    }
    if (minimumWidth !== null) {
        // No wider than the screen. A percentage would count as 0 in the width of a row around it.
        style.minWidth = `min(${minimumWidth}px, 100cqw)`;
    }
    // Else a Button's own smallest height would win over its HeightRequest.
    style.minHeight = minimumHeight !== null ? `${minimumHeight}px` : height !== null ? "0" : "";

    if (paddedTypes.has(node.type)) {
        const padding = thickness(node, "Padding");
        ["left", "top", "right", "bottom"].forEach((side, index) => style.setProperty(`--padding-${side}`, `${padding[index]}px`));
    }

    // An Apple Watch shows a control with a shape of its own as the List's row itself.
    const isRow = platform === "watchos" && ownShapeTypes.has(node.type) && isInList(node) && !target.classList.contains("compact") && node.type !== "IconButton" && node.type !== "Slider";
    const shapeStyle = isRow ? node.wrapper.style : style;
    // Its row also has the Background of any other control that is as wide as the row (ListRowBackground).
    const spansRow = platform === "watchos" && !ownShapeTypes.has(node.type) && isInList(node) && width === null && !keepWidthOptions.includes(attribute(node, "HorizontalOptions"));
    const animation = animationOf(node);
    // Also for when it has left (lookOutside).
    node.transitions = (attribute(node, "Transition") ?? "").split(", ");
    showTransitions(node, animation, new Set([style, shapeStyle]));
    if (node.type === "Card") {
        showCardBackground(node, shapeStyle, animation);
    } else {
        showBackground(node, spansRow ? node.wrapper.style : shapeStyle, animation);
    }
    if (node.type !== "Card" && (ownShapeTypes.has(node.type) || node.type === "Label" || node.type === "LabeledContent" || node.type === "Picker" || fullScreenPickers.has(node.type))) {
        target.classList.toggle("filled", node.background.css !== "");
        style.color = contentColor(attribute(node, "TextColor")) ?? "";
    }

    showTransform(node);
    const opacity = Number(attribute(node, "Opacity") ?? 1) * (!isEnabled(node) && (dimmedTypes.has(node.type) || (node.type === "Card" && node.events.has("click"))) ? 0.4 : 1);
    shapeStyle.opacity = opacity === 1 ? "" : String(opacity);
    repeat(node, shapeStyle === style ? opacity : 1);
    style.pointerEvents = isPlaceholder || attribute(node, "InputTransparent") === "true" ? "none" : "";
}

// As the Compose host does (RoundScreen.kt): how far a List's or ScrollView's first and last control are from the screen's
// edges depends on what they are, and on a round screen a row near the top or bottom gets only the width there is.
function fitScreen() {
    for (const node of narrowedNodes) {
        setOutside(node, 0, 0);
    }
    narrowedNodes.clear();

    const page = shownScreen();
    if (!page) {
        return;
    }
    const areas = page.overflow ? [page.overflow] : [...descendants(page)].filter((node) => (node.type === "List" || node.type === "ScrollView") && isVisible(node));
    areas.forEach(showEdgePadding);
    if (shownWatch.isRound) {
        (areas.length > 0 ? areas : [page]).forEach(fitRows);
    }
}

// The page on the screen, or the tab.
function shownScreen() {
    const stack = [...nodes.values()].find((node) => node.type === "NavigationStack");
    const page = stack && pages(stack).at(-1);
    return page && shownScreens(page).at(-1);
}

const narrowedNodes = new Set();

function* descendants(node) {
    for (const child of node.children) {
        yield child;
        yield* descendants(child);
    }
}

function rowsOf(node) {
    return node.children.filter((child) => child.type !== "#text" && isShown(child) && (node.type !== "ViewThatFits" || child === node.fitting));
}

function edgeRow(node, index) {
    const row = rowsOf(node).at(index);
    return row && columnTypes.has(row.type) ? edgeRow(row, index) ?? row : row;
}

function showEdgePadding(node) {
    const small = new Set(["Image", "ProgressView", "Gauge", toolbarType]);
    const texts = new Set(["Label", "LabeledContent", "SectionHeader", "SectionFooter"]);
    const first = (pageRow(node, "titleRow") ?? pageRow(node, "topBar") ?? edgeRow(node, 0))?.type;
    const last = (pageRow(node, "bottomBar") ?? edgeRow(node, -1))?.type;
    node.element.style.setProperty("--edge-top", texts.has(first) || small.has(first) ? "13cqh" : "23cqh");
    node.element.style.setProperty("--edge-bottom", small.has(last) ? "13cqh" : "23cqh");
}

// A narrower text gets higher and moves the other rows, so this takes a few rounds, the last of which only make rows narrower.
function fitRows(area) {
    const controls = area.type === "List" ? listItems(area).filter((item) => item.type !== "#text" && isShown(item)) : columnRows(area);
    const rowControls = controls.filter((control) => !control.element.classList.contains("fills-screen"));
    const items = [pageRow(area, "titleRow"), pageRow(area, "topBar"), ...rowControls, pageRow(area, "bottomBar")].filter(Boolean);
    const rows = area.type === "List" ? [items.at(0), items.at(-1)].filter(Boolean) : items;
    for (let round = 0; round < 8; round++) {
        const bounds = area.element.getBoundingClientRect();
        const outside = rows.map((row) => sidesOutside(row, area.element, bounds));
        let hasChanged = false;
        rows.forEach((row, index) => {
            const [start, end] = outside[index];
            const [shownStart, shownEnd] = row.outside ?? [0, 0];
            const isNarrower = start >= shownStart && end >= shownEnd;
            if ((start !== shownStart || end !== shownEnd) && (isNarrower || round < 4)) {
                setOutside(row, start, end);
                narrowedNodes.add(row);
                hasChanged = true;
            }
        });
        if (!hasChanged) {
            return;
        }
    }
}

// The rows of an area's stacks, each at a height of its own.
function columnRows(node) {
    return rowsOf(node).flatMap((child) => (columnTypes.has(child.type) ? columnRows(child) : [child]));
}

// How much of a row's column, where it starts and where it ends, isn't on the round screen at the row's height, once its area is scrolled
// to the top or the bottom.
function sidesOutside(row, areaElement, area) {
    const box = row.element.getBoundingClientRect();
    if (box.height === 0) {
        return [0, 0];
    }
    const radius = shownWatch.width / 2;
    const edgePadding = 2;
    const shape = row.type === "HorizontalScrollView" ? rowsOf(row)[0]?.type : row.type;
    const corner = Math.min(ownShapeTypes.has(shape) || shape === toolbarType || isPickerRow(row) ? 26 : 4, box.height / 2);
    const space = innerSpace(row);
    const top = box.top - area.top + areaElement.scrollTop;
    const below = Math.max(areaElement.scrollHeight, shownWatch.height) - top - box.height;
    const cornerDistance = Math.min(radius - Math.min(top + space.top, below + space.bottom), radius * 0.8) - corner;
    const halfWidth = cornerDistance <= 0 ? radius : corner + Math.sqrt((radius - edgePadding - corner) ** 2 - cornerDistance ** 2);
    const column = row.element.parentElement;
    const columnBox = column.getBoundingClientRect();
    const style = getComputedStyle(column);
    const left = columnBox.left - area.left + parseFloat(style.paddingLeft) + space.side;
    const right = columnBox.right - area.left - parseFloat(style.paddingRight) - space.side;
    const sides = [Math.max(0, Math.round(radius - halfWidth - left)), Math.max(0, Math.round(right - radius - halfWidth))];
    const outside = style.direction === "rtl" ? sides.reverse() : sides;
    const sum = outside[0] + outside[1];
    if (sum === 0 || row.type === "TextField" || row.type === "Editor") {
        return outside;
    }
    const margin = thickness(row, "Margin");
    const most = Math.max(0, Math.floor(right - left + 2 * space.side - margin[0] - margin[2] - longestWordWidth(row.element)));
    return sum <= most ? outside : outside.map((side) => Math.floor((side * most) / sum));
}

// The space in a row around its text, which may be off the screen.
function innerSpace(row) {
    if (row.type === "SectionHeader") {
        return { side: 14, top: 16, bottom: 8 };
    }
    if (row.type === "SectionFooter") {
        return { side: 14, top: 4, bottom: 8 };
    }
    return row.type === "LabeledContent" && (row.parent.type === "Section" || isInList(row)) ? { side: 14, top: 4, bottom: 4 } : { side: 0, top: 0, bottom: 0 };
}

// A row is never narrower than this: a corner that is a little off the screen reads better than half a word on each line.
function longestWordWidth(element) {
    return Math.ceil(widthAs(element, "as-longest-word"));
}

function widthAs(element, className) {
    element.classList.add(className);
    const { width } = element.getBoundingClientRect();
    element.classList.remove(className);
    return width;
}

// On top of the control's own margin.
function setOutside(node, start, end) {
    const margin = thickness(node, "Margin");
    node.outside = [start, end];
    node.element.style.marginInline = `${margin[0] + start}px ${margin[2] + end}px`;
    node.element.style.setProperty("--margin-width", `${margin[0] + margin[2] + start + end}px`);
}

const buttonTypes = new Set(["Button", "IconButton"]);
const ownShapeTypes = new Set(["Button", "IconButton", "NavigationLink", "Toggle", "CheckBox", "RadioButton", "TextField", "Editor", "Card", "Slider"]);
const paddedTypes = new Set(["VStack", "HStack", "ZStack", "Grid", "ScrollView", "HorizontalScrollView", "DigitalCrownRotation"]);
const dimmedTypes = new Set(["Button", "IconButton", "NavigationLink", "Toggle", "CheckBox", "RadioButton", "TextField", "Editor", "Picker", "DatePicker", "TimePicker", "DurationPicker", "Slider", "Stepper"]);

// "left top right bottom".
function thickness(node, name) {
    const value = attribute(node, name);
    const sides = (value ?? "0 0 0 0").split(" ").map(Number);
    if (sides.length === 4 && sides.every(Number.isFinite)) {
        return sides;
    }
    console.warn(`Watchious: unknown ${name} value ${value} on ${node.type}`);
    return [0, 0, 0, 0];
}

// What has the app's controls in a column, and isn't one itself.
const contentTypes = new Set(["Page", "Tab", "Notification"]);
const keepWidthOptions = ["Start", "Center", "End"];
const stretchingTypes = new Set(["Button", "NavigationLink", "LabeledContent", "Toggle", "CheckBox", "RadioButton", "TextField", "Editor", "NativeView", "HorizontalScrollView"]);
const stackTypes = new Set(["VStack", "DigitalCrownRotation", "Section", "Virtualize", "VirtualizeItem", "SwipeView"]);
// Whose own rows are kept to the round screen's width.
const columnTypes = new Set([...stackTypes, "ViewThatFits"]);
// In which a control can take the height that the others leave.
const heightTypes = new Set(["Page", "Tab", "VStack", "DigitalCrownRotation", "ViewThatFits"]);
// As wide as their content, unless something in them takes the whole width.
const rowsAcrossTypes = new Set(["HStack", "GridRow", "Grid", "ZStack"]);
// Which keep their size in a row.
const ownSizeTypes = new Set(["Spacer", "IconButton", "Gauge", "ProgressView", "Shape", "GraphicsView"]);
// Which share the width of a row on an Apple Watch.
const sharingTypes = new Set(["Button", "IconButton", "Toggle", "CheckBox", "RadioButton"]);
// What lays its children out side by side.
const rowTypes = new Set(["HStack", "HorizontalScrollView", "SectionHeader", "SectionFooter", "LabeledContent"]);
const scrollingTypes = new Set(["List", "ScrollView", "HorizontalScrollView"]);

function stretchesAcrossStack(child) {
    if (child.type === "Card" || child.type === "Slider" || child.type === "Stepper" || child.type === "Chart") {
        return fillsRow(child);
    }
    if (keepWidthOptions.includes(attribute(child, "HorizontalOptions")) || attribute(child, "WidthRequest") !== null || !isVisible(child)) {
        return false;
    }
    return (stretchingTypes.has(child.type) && !keepsCompactWidth(child)) || stackTypes.has(child.type) || (child.type === "Label" && spansWidth(child))
        || isBar(child) || (rowsAcrossTypes.has(child.type) && fillsRow(child));
}

// Material's compact button is as wide as its content, also in a column, unless the page wants it to fill that.
function keepsCompactWidth(node) {
    return platform === "wearos" && node.type === "Button" && isCompact(node) && attribute(node, "HorizontalOptions") !== "Fill";
}

function isBar(node) {
    const style = attribute(node, "Style");
    return (node.type === "ProgressView" && (style === "Linear" || (platform === "watchos" && style !== "Circular" && attribute(node, "Value") !== null)))
        || (node.type === "Gauge" && style !== "Circular" && style !== "CircularCapacity");
}

// Whether it takes the width that the others in its HStack leave, and so makes the HStack as wide as it can be.
function fillsRow(node) {
    if (!isVisible(node) || attribute(node, "WidthRequest") !== null) {
        return false;
    }
    if (node.type === "Slider" || node.type === "Stepper" || node.type === "Chart" || node.type === "NativeView" || node.type === "PickerGroup" || (platform === "watchos" && (node.type === "TextField" || node.type === "Editor"))) {
        return true;
    }
    if (platform === "watchos" && sharingTypes.has(node.type) && isInStackRow(node)) {
        return attribute(node, "Style") !== "Plain" && !(node.type === "IconButton" && attribute(node, "HeightRequest") !== null);
    }
    if (node.type === "LabeledContent" || node.type === "NavigationLink") {
        return !keepWidthOptions.includes(attribute(node, "HorizontalOptions"));
    }
    switch (node.type) {
        case "Card":
            return true;
        case "HStack":
        case "GridRow":
            return node.children.some((child) => child.type === "Spacer" || fillsRow(child));
        case "ZStack":
            return (attribute(node, "HorizontalOptions") === "Fill" && !isPlacedInRow(node))
                || node.children.some((child) => child.type !== "Spacer" && stretchesAcrossOverlay(child));
        case "Grid":
            return (attribute(node, "ColumnDefinitions") ?? "").includes("*") && !keepWidthOptions.includes(attribute(node, "HorizontalOptions"));
        default:
            return isBar(node);
    }
}

// Whether it has no width of its own, or something in it has none.
function takesAnyWidth(node) {
    if (attribute(node, "WidthRequest") !== null || !isVisible(node)) {
        return false;
    }
    return ["TextField", "Editor", "Slider", "Stepper", "Chart", "NativeView", "HorizontalScrollView", "PickerGroup"].includes(node.type) || isBar(node)
        || (node.type === "Grid" && fillsRow(node)) || (node.type === "HStack" && node.children.some((child) => child.type === "Spacer"))
        || node.children.some(takesAnyWidth);
}

// A stack in a ZStack is only as wide as its content.
function stretchesAcrossOverlay(child) {
    return stackTypes.has(child.type)
        ? isVisible(child) && attribute(child, "WidthRequest") === null
            && (attribute(child, "HorizontalOptions") === "Fill" || child.children.some(stretchesAcrossStack))
        : stretchesAcrossStack(child);
}

// The app's theme (ITheme), whose colors the NavigationStack has. The ones it doesn't set are the platform's own.
const platformColors = platform === "watchos"
    ? new Map([["Primary", "#FFFFFFFF"], ["OnPrimary", "#000000FF"], ["Surface", "#222224FF"], ["OnSurface", "#FFFFFFFF"], ["Error", "#FF453AFF"], ["OnError", "#FFFFFFFF"]])
    : new Map([["Primary", "#E9DDFFFF"], ["OnPrimary", "#210F48FF"], ["Surface", "#332E3CFF"], ["OnSurface", "#F6EDFFFF"], ["Error", "#F2B8B5FF"], ["OnError", "#410E0BFF"]]);
let themeColors = platformColors;
let hasToldAboutDynamicColor = false;

function showTheme(stack) {
    themeColors = new Map([...platformColors].map(([name, color]) => [name, hexColor(attribute(stack, name)) ?? color]));
    for (const [name, color] of themeColors) {
        watch.style.setProperty(`--${name.replace(/(?<=[a-z])[A-Z]/g, (letter) => `-${letter}`).toLowerCase()}`, color);
    }
    watch.classList.toggle("tinted", attribute(stack, "Primary") !== null);
    if (attribute(stack, "UseDynamicColor") === "true" && platform === "wearos" && !hasToldAboutDynamicColor) {
        hasToldAboutDynamicColor = true;
        console.info("Watchious: UseDynamicColor takes the colors of the watch face. The preview has none, and shows the theme's own.");
    }
}

// A color as C# sends it (Color.ToProtocol): #RRGGBBAA, or the name of one of the theme's (ThemeColors). Null for any other.
function cssColor(value) {
    return themeColors.get(value) ?? hexColor(value);
}

// Of a text or an icon. On Wear OS's dimmed screen it stands on black, whatever is behind it on the lit one, so a dark one is the theme's.
function contentColor(value) {
    const color = cssColor(value);
    const [red, green, blue] = [1, 3, 5].map((start) => (parseInt((color ?? "#ffffffff").slice(start, start + 2), 16) / 255) ** 2.2);
    return isWithoutFills() && 0.2126 * red + 0.7152 * green + 0.0722 * blue < 0.18 ? null : color;
}

// Wear OS wants most of its dimmed screen black.
function isWithoutFills() {
    return isAmbient && platform === "wearos";
}

function hexColor(value) {
    return /^#[0-9A-Fa-f]{8}$/.test(value ?? "") ? value : null;
}

// A background as C# resolved it (Brush.ToProtocol): a color (cssColor), or "linear x1 y1 x2 y2" or "radial cx cy r" followed
// by each stop's color and offset, with MAUI's points relative to the page or control. Both gradients are drawn in its pixels, as the
// hosts draw them (a linear one's bands are square to the line on screen, a radial one is a circle sized from the longer side), by an
// SVG picture without a size of its own, which follows the element's. A right-to-left layout turns them around like what is on them.
function cssBackground(node) {
    return drawnBackground(backgroundOf(node));
}

function backgroundOf(node) {
    if (isWithoutFills() || (isAmbient && (node.type === "Page" || node.type === "Tab"))) {
        return null;
    }
    const parsed = brushOf(node, "Background");
    return parsed?.numbers && isRightToLeft(node) ? { ...parsed, numbers: turnedAround(parsed) } : parsed;
}

function brushOf(node, name) {
    const value = attribute(node, name);
    if (!value) {
        return null;
    }
    const parsed = parseBackground(value.split(" "));
    if (!parsed) {
        console.warn(`Watchious: unknown ${name} value ${value} on ${node.type}`);
    }
    return parsed;
}

function turnedAround({ shape, numbers }) {
    // Each x is the first number of its point.
    const isX = (index) => index === 0 || (shape === "linear" && index === 2);
    return numbers.map((number, index) => (isX(index) ? 1 - number : number));
}

function drawnBackground(parsed) {
    if (parsed === null || parsed.shape === "color") {
        return parsed?.color ?? "";
    }
    const percent = (number) => `${number * 100}%`;
    let content;
    if (parsed.shape === "linear") {
        const [x1, y1, x2, y2] = parsed.numbers.map(percent);
        content = `<linearGradient id='g' gradientUnits='userSpaceOnUse' x1='${x1}' y1='${y1}' x2='${x2}' y2='${y2}'>${svgStops(parsed.stops)}`
            + "</linearGradient><rect width='100%' height='100%' fill='url(#g)'/>";
    } else {
        // The inner picture starts at the center, and its unit is the longer side.
        const [cx, cy, radius] = parsed.numbers;
        content = `<svg x='${percent(cx)}' y='${percent(cy)}' width='100%' height='100%' viewBox='0 0 1 1' preserveAspectRatio='xMinYMin slice' overflow='visible'>`
            + `<radialGradient id='g' gradientUnits='userSpaceOnUse' cx='0' cy='0' r='${Math.max(radius, 0.002)}'>${svgStops(parsed.stops)}`
            + "</radialGradient><rect x='-9' y='-9' width='18' height='18' fill='url(#g)'/></svg>";
    }
    const svg = `<svg xmlns='http://www.w3.org/2000/svg'>${content}</svg>`;
    return `center / 100% 100% no-repeat url("data:image/svg+xml,${encodeURIComponent(svg)}")`;
}

// SVG mixes the color of a transparent stop into the gradient, which the watches don't: it takes its neighbors' colors here.
function svgStops(stops) {
    const isTransparent = (stop) => stop.color.endsWith("00");
    return stops.flatMap((stop, index) => (isTransparent(stop) ? [stops[index - 1], stops[index + 1]] : [stop])
        .filter(Boolean)
        .map((colored) => `<stop offset='${stop.offset}' stop-color='${colored.color.slice(0, 7)}' stop-opacity='${parseInt(stop.color.slice(7), 16) / 255}'/>`))
        .join("");
}

// Null for a value the hosts would refuse too.
function parseBackground(parts) {
    const toNumber = (text) => (text === "" ? NaN : Number(text));
    if (parts.length === 1) {
        const color = cssColor(parts[0]);
        return color ? { shape: "color", color } : null;
    }
    const [shape, ...rest] = parts;
    const count = shape === "linear" ? 4 : shape === "radial" ? 3 : 0;
    const stopParts = rest.slice(count);
    if (count === 0 || rest.length < count || stopParts.length < 4 || stopParts.length % 2 !== 0) {
        return null;
    }
    const numbers = rest.slice(0, count).map(toNumber);
    const stops = [];
    for (let index = 0; index < stopParts.length; index += 2) {
        stops.push({ color: cssColor(stopParts[index]), offset: toNumber(stopParts[index + 1]) });
    }
    const isValid = numbers.every(Number.isFinite)
        && stops.every((stop) => stop.color && Number.isFinite(stop.offset));
    return isValid ? { shape, numbers, stops } : null;
}

const screenTypes = new Set(["List", "ScrollView", "TabView"]);
const drawnTypes = new Set(["Shape", "GraphicsView"]);

// Whether it fills the page.
function scrolls(node) {
    return isVisible(node) && (screenTypes.has(node.type) || node.children.some(scrolls));
}

function containsScrolling(node) {
    return screenTypes.has(node.type) || node.children.some(containsScrolling);
}

function flexAlignment(options, stretches) {
    switch (options) {
        case "Start":
            return "flex-start";
        case "Center":
            return "center";
        case "End":
            return "flex-end";
        case "Fill":
            return stretches ? "stretch" : "center";
        default:
            return "";
    }
}

function followTime(node, isSelfUpdating) {
    if (!isSelfUpdating) {
        selfUpdatingNodes.delete(node);
        return;
    }
    selfUpdatingNodes.add(node);
    if (!isFollowingTime) {
        isFollowingTime = true;
        setTimeout(showTime, 100);
    }
}

function showTime() {
    for (const node of [...selfUpdatingNodes]) {
        if (nodes.get(node.id) !== node) {
            selfUpdatingNodes.delete(node);
        } else if (node.type === "ProgressView") {
            renderProgress(node);
        } else if (labelText(node) !== node.shownText) {
            markChanged(node);
        }
    }
    if (changedNodes.size > 0) {
        redraw();
    }
    isFollowingTime = selfUpdatingNodes.size > 0;
    if (isFollowingTime) {
        setTimeout(showTime, 100);
    }
}

function timerOf(node) {
    const start = attribute(node, "TimerStart");
    const end = attribute(node, "TimerEnd");
    return start === null || end === null ? null : { start: Number(start), end: Number(end), countsDown: attribute(node, "CountsDown") !== "false" };
}

function timerFraction(timer) {
    const elapsed = timer.end === timer.start ? 1 : Math.min(Math.max((Date.now() - timer.start) / (timer.end - timer.start), 0), 1);
    return timer.countsDown ? 1 - elapsed : elapsed;
}

// Whether the text has digits that change while someone looks at it.
function isCounting(node) {
    return attribute(node, "TimerStart") !== null || (attribute(node, "Date") !== null && !["Time", "Date"].includes(attribute(node, "DateStyle")));
}

function labelText(node) {
    const ambientText = attribute(node, "AmbientText");
    if (isAmbient && ambientText !== null) {
        return ambientText;
    }
    const timer = timerOf(node);
    if (timer !== null) {
        const now = Math.min(Math.max(Date.now(), timer.start), timer.end);
        const isRunning = now >= timer.start && now < timer.end;
        return clockText(timer.countsDown ? Math.ceil((timer.end - now) / 1000) : Math.floor((now - timer.start) / 1000), isAmbient && isRunning);
    }
    const date = attribute(node, "Date");
    if (date === null) {
        return node.children.filter((child) => child.type === "#text").map((child) => child.text ?? "").join("");
    }
    const elapsed = Math.floor((Date.now() - Number(date)) / 1000);
    switch (attribute(node, "DateStyle")) {
        case "Date":
            return new Intl.DateTimeFormat(appLanguage, { dateStyle: "long" }).format(new Date(Number(date)));
        case "Relative":
            return distance(Number(date), elapsed).map(([unit, amount]) => unitText(unit, amount, "short")).join(" ");
        case "Offset": {
            const [unit, amount] = distance(Number(date), elapsed)[0];
            return `${elapsed < 0 ? "\u2212" : "+"}${unitText(unit, amount, "long")}`;
        }
        case "Timer":
            return clockText(Math.abs(elapsed), isAmbient);
        default:
            // "Time"
            return new Intl.DateTimeFormat(appLanguage, { timeStyle: "short" }).format(new Date(Number(date)));
    }
}

// On the dimmed screen both watches hide the seconds, which would stand still.
function clockText(seconds, hidesSeconds) {
    const twoDigits = (number) => String(number).padStart(2, "0");
    const [hours, minutes] = [Math.floor(seconds / 3600), Math.floor(seconds / 60) % 60];
    const lastPart = hidesSeconds ? "--" : twoDigits(seconds % 60);
    return hours > 0 ? `${hours}:${twoDigits(minutes)}:${lastPart}` : `${minutes}:${lastPart}`;
}

function unitText(unit, amount, unitDisplay) {
    return new Intl.NumberFormat(appLanguage, { style: "unit", unit, unitDisplay }).format(amount);
}

// In the largest unit that fits and the next one, as on both watches: "1 hr 0 min", but "1 day" without its 0 hours.
function distance(date, elapsedSeconds) {
    const [from, to] = [date, date + elapsedSeconds * 1000].sort((first, second) => first - second).map((time) => new Date(time));
    const after = (months) => {
        const time = new Date(from);
        time.setMonth(time.getMonth() + months);
        return time;
    };
    let months = (to.getFullYear() - from.getFullYear()) * 12 + to.getMonth() - from.getMonth();
    months -= after(months) > to ? 1 : 0;
    const seconds = Math.floor((to - after(months)) / 1000);
    const units = [
        ["year", Math.floor(months / 12)],
        ["month", months % 12],
        ["day", Math.floor(seconds / 86400)],
        ["hour", Math.floor(seconds / 3600) % 24],
        ["minute", Math.floor(seconds / 60) % 60],
        ["second", seconds % 60],
    ].slice(0, isAmbient ? 5 : 6);
    const largest = units.findIndex(([, amount]) => amount > 0);
    const shown = largest < 0 ? units.slice(-1) : units.slice(largest, largest + 2);
    return shown.filter(([, amount], index) => index === 0 || amount > 0 || ["hour", "minute"].includes(shown[0][0]));
}

function renderProgress(node) {
    const target = node.element;
    const text = attribute(node, "Text");
    const timer = timerOf(node);
    const value = timer === null ? attribute(node, "Value") : timerFraction(timer);
    followTime(node, timer !== null);
    const parts = [];
    if (text) {
        const label = element("span", "label note");
        label.textContent = text;
        parts.push(label);
    }
    const style = attribute(node, "Style") ?? "Automatic";
    if (value === null) {
        parts.push(element("div", "spinner"));
        if (platform === "watchos") {
            parts.reverse();
        }
    } else if (style === "Circular" || (style === "Automatic" && platform === "wearos")) {
        const ring = element("div", "ring");
        const sides = ["WidthRequest", "HeightRequest"].map((name) => attribute(node, name)).filter((side) => side !== null).map((side) => `${side}px`);
        ring.style.width = `min(${[...sides, "var(--ring-side)"].join(", ")})`;
        parts.push(ring);
    } else {
        parts.push(element("div", "progress-bar"));
    }
    target.classList.toggle("circular", parts.at(-1).className === "ring");
    // On the control, which stays, so that it can move.
    target.style.setProperty("--fraction", Math.min(Math.max(Number(value ?? 0), 0), 1));
    target.replaceChildren(...parts);
}

// The keys that a phone or tablet shows for a TextField's Keyboard.
const inputModes = { Numeric: "decimal", Telephone: "tel", Email: "email", Url: "url" };

function showText(node) {
    const input = node.element;
    const text = attribute(node, "Text") ?? "";
    // Even the same value would move the cursor to the end.
    if (input.rest === undefined && input.value !== text) {
        input.value = text;
    }
}

function renderPicker(node) {
    const target = node.element;
    const text = attribute(node, "Text") ?? "";
    const items = attribute(node, "Items") ?? "";
    const isRow = isPickerRow(node);
    const chosen = items.split("\n")[Number(attribute(node, "SelectedIndex") ?? 0)] ?? "";
    // Like a Button with two texts, and the browser's own list of the options over it.
    showChoice(target, text, chosen);
    if (!isRow) {
        target.text.textContent = text;
    }
    setChildren(target, [isRow ? target.texts : target.text, target.select]);
    for (const name of ["button", "as-row"]) {
        target.classList.toggle(name, isRow);
    }
    target.select.disabled = !isEnabled(node);
    const hasOtherItems = target.items !== items;
    if (hasOtherItems) {
        target.items = items;
        target.select.replaceChildren(...(items === "" ? [] : items.split("\n")).map((item) => {
            const option = element("option");
            option.textContent = item;
            return option;
        }));
    }
    if (target.rest === undefined || hasOtherItems) {
        target.select.selectedIndex = Number(attribute(node, "SelectedIndex") ?? 0);
    }
}

// A row's text and what is chosen, which stands alone without one.
function showChoice(target, text, chosen) {
    target.text.textContent = text === "" ? chosen : text;
    target.setting.textContent = text === "" ? "" : chosen;
    setChildren(target.texts, [target.text, target.setting]);
}

function renderDateOrTime(node) {
    const target = node.element;
    const isDate = node.type === "DatePicker";
    const value = attribute(node, isDate ? "Date" : "Time") ?? "";
    const showsSeconds = !isDate && attribute(node, "ShowsSeconds") === "true";
    const format = isDate ? { dateStyle: "medium" } : { timeStyle: showsSeconds ? "medium" : "short" };
    const moment = new Date(isDate ? `${value}T00:00:00Z` : `1970-01-01T${value}Z`);
    showChoice(target, attribute(node, "Text") ?? "", new Intl.DateTimeFormat(appLanguage, { ...format, timeZone: "UTC" }).format(moment));
    if (isDate) {
        target.input.min = attribute(node, "MinimumDate") ?? "";
        target.input.max = attribute(node, "MaximumDate") ?? "";
    } else {
        target.input.step = showsSeconds ? "1" : "60";
    }
    // Seconds that aren't shown would make it an invalid time.
    target.input.value = isDate || showsSeconds ? value : value.slice(0, 5);
    target.input.disabled = !isEnabled(node);
}

// The browser has no input for it, so each unit is a list of its own.
function renderDuration(node) {
    const target = node.element;
    const duration = Number(attribute(node, "Duration") ?? 0);
    const units = attribute(node, "Units") ?? "";
    const parts = target.parts.filter((part) => units.toLowerCase().includes(part.unit));
    for (const part of parts) {
        if (target.rest === undefined) {
            part.selectedIndex = Math.floor(duration / part.seconds) % part.count;
        }
        part.disabled = !isEnabled(node);
    }
    // As on the watches, a zero shows only while the mouse is on the row.
    const last = parts.findLast((part) => part.selectedIndex > 0) ?? parts.at(-1);
    for (const part of parts) {
        part.classList.toggle("zero", part.selectedIndex === 0 && part !== last);
    }
    target.text.textContent = attribute(node, "Text") ?? "";
    setChildren(target.setting, parts);
    setChildren(target.texts, [target.text, target.setting]);
}

// Whether a Picker opens its options, instead of being a wheel, as in both hosts.
function isPickerRow(node) {
    if (fullScreenPickers.has(node.type)) {
        return true;
    }
    if (node.type !== "Picker" || node.parent?.type === "PickerGroup") {
        return false;
    }
    const style = attribute(node, "Style") ?? "Automatic";
    if (style !== "Automatic") {
        return style === "NavigationLink";
    }
    let around = node.parent;
    while (around && around.type !== "List") {
        around = around.parent;
    }
    return Boolean(around);
}

const fullScreenPickers = new Set(["DatePicker", "TimePicker", "DurationPicker"]);
const durationParts = [
    { unit: "hour", seconds: 3600, count: 100 },
    { unit: "minute", seconds: 60, count: 60 },
    { unit: "second", seconds: 1, count: 60 },
];

// How a control gets to its new look (View.Animation in C#), with the curves that both hosts have. Null for one that is there at once.
function animationOf(node, name = "Animation") {
    const value = attribute(node, name);
    return value === null ? null : parseAnimation(node, name, value);
}

function parseAnimation(node, name, value) {
    const [curve, seconds, bounce] = value.split(" ");
    const easing = { Linear: "linear", EaseIn: "ease-in", EaseOut: "ease-out", EaseInOut: "ease-in-out" }[curve];
    if (easing) {
        return { seconds: Number(seconds), easing };
    }
    if (curve !== "Spring") {
        console.warn(`Watchious: unknown ${name} value ${value} on ${node.type}`);
        return springOf();
    }
    return springOf(Number(seconds), Number(bounce));
}

// CSS has no springs, but takes the points of a curve.
function springOf(seconds = 0.5, bounce = 0) {
    const speed = 2 * Math.PI / seconds;
    const damping = 1 - bounce;
    const swing = speed * Math.sqrt(1 - damping ** 2);
    const rest = (time) => Math.exp(-damping * speed * time)
        * (bounce === 0 ? 1 + speed * time : Math.cos(swing * time) + damping * speed / swing * Math.sin(swing * time));
    // By then less than a thousandth of the way is left.
    const duration = 9.3 / (damping * speed);
    const count = Math.ceil(40 / damping);
    const points = Array.from({ length: count }, (_, index) => (1 - rest(index / count * duration)).toFixed(4));
    return { seconds: duration, easing: `linear(${points.join(", ")}, 1)` };
}

// How C#'s ScaleToAsync and the others get there: "Scale Linear 0.25, Rotation Spring 0.5 0". Else it is the control's Animation.
function motionOf(node, kind) {
    const motion = attribute(node, "Motion")?.split(", ").find((part) => part.startsWith(`${kind} `));
    return motion ? parseAnimation(node, "Motion", motion.slice(kind.length + 1)) : animationOf(node);
}

// "1.5 90 0 -10": the scale, the rotation and the translation. Each is a property of its own, as it can have its own time.
function showTransform(node) {
    const { element: target } = node;
    const value = attribute(node, "Transform");
    // One that has lost it goes back with its Animation.
    node.isTransformed ||= value !== null;
    target.classList.toggle("transformed", node.isTransformed || node.attributes.has("RepeatingAnimation"));
    const [scale, rotation, x, y] = (value ?? "1 0 0 0").split(" ");
    target.style.setProperty("--scale", scale);
    target.style.setProperty("--rotation", `${rotation}deg`);
    target.style.setProperty("--move-x", `${x}px`);
    target.style.setProperty("--move-y", `${y}px`);
}

// "Pulse 1 1.2": its kind, the seconds of a round, and how large or visible the control is halfway.
function repeat(node, opacity) {
    const { element: target } = node;
    const [kind, seconds, amount] = attribute(node, "RepeatingAnimation")?.split(" ") ?? [];
    const looks = {
        Pulse: [{ "--round-scale": 1 }, { "--round-scale": amount }, { "--round-scale": 1 }],
        Fade: [{ opacity }, { opacity: opacity * amount }, { opacity }],
        Spin: [{ "--round-rotation": "0deg" }, { "--round-rotation": "360deg" }],
    };
    if (kind && !looks[kind]) {
        console.warn(`Watchious: unknown RepeatingAnimation value ${kind} on ${node.type}`);
    }
    const look = canMove() ? looks[kind] : undefined;
    const key = look && JSON.stringify(look);
    if (node.round?.key !== key || node.round?.target !== target) {
        node.round?.animation.cancel();
        const easing = kind === "Spin" ? "linear" : "ease-in-out";
        node.round = look && { key, target, animation: target.animate(look.map((step) => ({ ...step, easing })), { duration: 1000, iterations: Infinity }) };
    }
    // Another pace goes on from where the round is.
    node.round?.animation.updatePlaybackRate(1 / seconds);
}

function canMove() {
    return !isAmbient && !isMotionReduced && root.element.animate !== undefined;
}

function showTransitions(node, animation, styles) {
    // Without an Animation, Wear OS's rings and bars move as Material's do. A timer's move all the time.
    const isValue = (node.type === "ProgressView" || node.type === "Gauge") && !node.attributes.has("TimerStart");
    const fraction = isValue ? animation ?? (platform === "wearos" ? springOf(0.35) : null) : null;
    const [scale, rotation, translation] = ["Scale", "Rotation", "Translation"].map((kind) => motionOf(node, kind));
    const drawn = [["--scale", scale], ["--rotation", rotation], ["--move-x", translation], ["--move-y", translation]];
    const transitions = [["opacity", motionOf(node, "Opacity")], ...drawn, ["color", animation], ["background-color", animation], ["--fraction", fraction]]
        .filter(([, used]) => used !== null && canMove())
        .map(([name, used]) => `${name} ${used.seconds}s ${used.easing}`);
    for (const style of styles) {
        style.transition = transitions.join(", ");
    }
}

// CSS moves a color, but no gradient, so the page draws each picture of its way.
function showBackground(node, style, animation) {
    const last = node.background?.style === style ? node.background : null;
    if (node.background && !last) {
        node.background.style.background = "";
    }
    const to = backgroundOf(node);
    const css = drawnBackground(to);
    if (last?.css === css) {
        return;
    }
    const isColor = (background) => !background?.numbers;
    const from = last ? last.shown : to;
    node.background = { style, css, shown: to };
    last?.clock?.cancel();
    style.background = css;
    const way = animation !== null && canMove() && !(isColor(from) && isColor(to)) ? alikeGradients(from, to) : null;
    if (way === null) {
        return;
    }
    const background = node.background;
    background.clock = drawWay(node, animation, (progress) => {
        background.shown = progress === null ? to : gradientBetween(...way, progress);
        if (node.background === background) {
            style.background = drawnBackground(background.shown);
        }
    });
}

// Calls draw for each picture of an animation, with how much of the way is done, and with null at the end.
function drawWay(node, animation, draw) {
    const clock = play(node.element, [], animation);
    const drawNext = () => {
        const progress = clock.effect.getComputedTiming().progress;
        draw(progress);
        if (progress !== null) {
            requestAnimationFrame(drawNext);
        }
    };
    drawNext();
    return clock;
}

// From or to a color, or nothing, it is the same gradient in only that color. Null for two of another kind.
function alikeGradients(one, other) {
    const like = (background, gradient) => background?.numbers ? background : {
        ...gradient,
        stops: gradient.stops.map((stop) => ({ ...stop, color: background?.color ?? `${stop.color.slice(0, 7)}00` })),
    };
    const gradients = [like(one, other), like(other, one)];
    return gradients[0].shape === gradients[1].shape && gradients[0].stops.length === gradients[1].stops.length ? gradients : null;
}

function gradientBetween(from, to, progress) {
    const between = (one, other) => one + (other - one) * progress;
    return {
        shape: to.shape,
        numbers: to.numbers.map((number, index) => between(from.numbers[index], number)),
        stops: to.stops.map((stop, index) => ({ offset: between(from.stops[index].offset, stop.offset), color: colorBetween(from.stops[index].color, stop.color, between) })),
    };
}

function colorBetween(from, to, between) {
    // A transparent color has none of its own.
    const [first, second] = [from, to].map((color, index) => (color.endsWith("00") ? `${[to, from][index].slice(0, 7)}00` : color));
    const channel = (color, start) => parseInt(color.slice(start, start + 2), 16);
    return `#${[1, 3, 5, 7].map((start) => Math.round(Math.min(Math.max(between(channel(first, start), channel(second, start)), 0), 255)).toString(16).padStart(2, "0")).join("")}`;
}

// The shapes of Watchious.Controls.Shapes, whose outline C# sends as numbers (Shape.cs), as both hosts draw them. They stay as they are when the
// layout runs from right to left.
const numbersOfKind = { rectangle: 4, ellipse: 0, arc: 2 };
const numbersOfCommand = { M: 2, L: 2, C: 6, Z: 0 };

// "rectangle" with the radii of its corners from the top left one clockwise, "ellipse", "arc" with its start and length in degrees clockwise
// from the top, or a path: how it is filled, its left, top, right and bottom end, and its commands, each before its own numbers.
function geometryOf(node, value = attribute(node, "Geometry") ?? "") {
    const [kind, ...parts] = value.split(" ");
    const isPath = kind === "path";
    const rest = isPath ? parts.slice(1) : parts;
    const commands = rest.filter((part) => Object.hasOwn(numbersOfCommand, part)).join("");
    const numbers = rest.filter((part) => !Object.hasOwn(numbersOfCommand, part)).map(Number);
    const count = isPath ? [...commands].reduce((sum, command) => sum + numbersOfCommand[command], 4) : numbersOfKind[kind];
    if (numbers.length !== count || !numbers.every(Number.isFinite)) {
        console.warn(`Watchious: unknown geometry ${value} on ${node.type}`);
        return { kind: "rectangle", numbers: [0, 0, 0, 0], commands: "" };
    }
    return { kind: isPath ? parts[0] : kind, numbers, commands, isPath };
}

function lookOfShape(node) {
    const thickness = Number(attribute(node, "StrokeThickness") ?? 1);
    const stroke = thickness > 0 ? brushOf(node, "Stroke") : null;
    return {
        ...geometryOf(node),
        stretch: choiceOf(node, "Stretch", ["None", "Fill", "Uniform", "UniformToFill"]),
        fill: brushOf(node, "Fill"),
        stroke,
        thickness: stroke ? thickness : 0,
    };
}

// One of the names that the attribute can have, the first of which C# doesn't send.
function choiceOf(node, name, names) {
    const value = attribute(node, name) ?? names[0];
    if (!names.includes(value)) {
        console.warn(`Watchious: unknown ${name} value ${value} on ${node.type}`);
        return names[0];
    }
    return value;
}

function renderShape(node) {
    const { element: target } = node;
    const to = lookOfShape(node);
    // A path that isn't scaled takes the room from the control's top left to its furthest point.
    const [width, height] = to.isPath && to.stretch === "None" ? to.numbers.slice(2, 4).map((end) => Math.max(end + to.thickness / 2, 0)) : [40, 40];
    target.style.setProperty("--own-width", `${width}px`);
    target.style.setProperty("--own-height", `${height}px`);
    const dashes = (attribute(node, "StrokeDashArray") ?? "").split(" ").filter(Boolean).map((length) => Number(length) * to.thickness);
    node.pen = {
        "stroke-linecap": { Flat: "butt", Square: "square", Round: "round" }[choiceOf(node, "StrokeLineCap", ["Flat", "Square", "Round"])],
        "stroke-linejoin": choiceOf(node, "StrokeLineJoin", ["Miter", "Bevel", "Round"]).toLowerCase(),
        "stroke-dasharray": dashes.join(" ") || "none",
        "stroke-miterlimit": 10,
    };

    const key = JSON.stringify(to);
    if (node.look?.key === key) {
        return;
    }
    const from = node.look?.shown;
    node.look?.clock?.cancel();
    const look = { key, shown: to };
    node.look = look;
    const animation = animationOf(node);
    if (from && animation !== null && canMove()) {
        look.clock = drawWay(node, animation, (progress) => {
            look.shown = progress === null ? to : shapeBetween(from, to, progress);
            if (node.look === look) {
                drawShape(node);
            }
        });
    }
}

function shapeBetween(from, to, progress) {
    const between = (one, other) => one + (other - one) * progress;
    const isAlike = from.kind === to.kind && from.commands === to.commands && from.stretch === to.stretch;
    return {
        ...to,
        numbers: isAlike ? to.numbers.map((number, index) => between(from.numbers[index], number)) : to.numbers,
        thickness: between(from.thickness, to.thickness),
        fill: brushBetween(from.fill, to.fill, progress),
        stroke: brushBetween(from.stroke, to.stroke, progress),
    };
}

function brushBetween(from, to, progress) {
    if (from?.numbers || to?.numbers) {
        const way = alikeGradients(from, to);
        return way === null ? to : gradientBetween(...way, progress);
    }
    const [first, last] = [from?.color, to?.color].map((color, index) => color ?? `${([to, from][index]?.color ?? "#000000").slice(0, 7)}00`);
    return from || to ? { shape: "color", color: colorBetween(first, last, (one, other) => one + (other - one) * progress) } : null;
}

// Once it has its place, as its lines are as thick in any size.
function drawShape(node) {
    const { picture, offsetWidth: width = 0, offsetHeight: height = 0 } = node.element;
    const { fill, stroke, thickness, stretch, kind, isPath } = node.look.shown;
    // Most of Wear OS's dimmed screen has to stay black, so a line there is thin, and what is only filled gets one around it.
    const isDimmed = isWithoutFills();
    const isOutlined = isDimmed && thickness === 0;
    const outline = outlineOf(node.look.shown, width, height, (isOutlined ? 2 : thickness) / 2);
    const layers = [];
    const add = (name, brush, attributes) => {
        const layer = document.createElementNS(picture.namespaceURI, "path");
        const paint = paintOf(brush, `shape-${node.id}-${name}`, { x: 0, y: 0, width, height });
        const all = { d: outline, "fill-rule": isPath && kind === "Nonzero" ? "nonzero" : "evenodd", fill: "none", ...attributes(paint.value) };
        for (const [attributeName, value] of Object.entries(all)) {
            layer.setAttribute(attributeName, value);
        }
        layers.push(...paint.definitions, layer);
    };
    if (fill && !isDimmed) {
        add("fill", fill, (value) => ({ fill: value }));
    } else if (fill && isOutlined) {
        add("fill", fill, (value) => ({ stroke: value, "stroke-width": 2 }));
    }
    if (stroke && thickness > 0) {
        add("stroke", stroke, (value) => ({ stroke: value, "stroke-width": isDimmed ? Math.min(thickness, 2) : thickness, ...node.pen }));
    }
    picture.replaceChildren(...layers);
    picture.style.overflow = stretch === "UniformToFill" ? "hidden" : "visible";
}

// A gradient's points are relative to an area, and a radial one's radius to its longer side.
function paintOf(brush, id, { x, y, width, height }) {
    if (brush.shape === "color") {
        return { value: brush.color, definitions: [] };
    }
    const definition = document.createElementNS("http://www.w3.org/2000/svg", `${brush.shape}Gradient`);
    const { numbers } = brush;
    const place = brush.shape === "linear"
        ? { x1: x + numbers[0] * width, y1: y + numbers[1] * height, x2: x + numbers[2] * width, y2: y + numbers[3] * height }
        : { cx: x + numbers[0] * width, cy: y + numbers[1] * height, r: Math.max(numbers[2] * Math.max(width, height), 0.5) };
    for (const [name, value] of Object.entries({ id, gradientUnits: "userSpaceOnUse", ...place })) {
        definition.setAttribute(name, value);
    }
    definition.append(...brush.stops.map(({ color, offset }) => {
        const stop = document.createElementNS(definition.namespaceURI, "stop");
        stop.setAttribute("stop-color", color);
        stop.setAttribute("offset", offset);
        return stop;
    }));
    return { value: `url(#${id})`, definitions: [definition] };
}

function outlineOf(shape, width, height, halfLine) {
    const inset = Math.min(halfLine, width / 2, height / 2);
    const area = { x: inset, y: inset, width: width - 2 * inset, height: height - 2 * inset };
    const across = area.width / 2;
    const down = area.height / 2;
    const at = (x, y) => `${Number(x.toFixed(3))} ${Number(y.toFixed(3))}`;
    if (shape.isPath) {
        return pathIn(shape, area, at);
    }
    if (shape.kind === "rectangle") {
        const [topLeft, topRight, bottomRight, bottomLeft] = shape.numbers.map((radius) => Math.min(Math.max(radius - inset, 0), across, down));
        const right = area.x + area.width;
        const bottom = area.y + area.height;
        const corner = (radius, x, y) => (radius > 0 ? `A ${at(radius, radius)} 0 0 1 ${at(x, y)}` : "");
        return [
            `M ${at(area.x + topLeft, area.y)}`, `L ${at(right - topRight, area.y)}`, corner(topRight, right, area.y + topRight),
            `L ${at(right, bottom - bottomRight)}`, corner(bottomRight, right - bottomRight, bottom),
            `L ${at(area.x + bottomLeft, bottom)}`, corner(bottomLeft, area.x, bottom - bottomLeft),
            `L ${at(area.x, area.y + topLeft)}`, corner(topLeft, area.x + topLeft, area.y), "Z",
        ].filter(Boolean).join(" ");
    }
    const [start, sweep] = shape.kind === "arc" ? shape.numbers : [0, 360];
    const pointAt = (degrees) => {
        const angle = (degrees - 90) * Math.PI / 180;
        return at(area.x + across + across * Math.cos(angle), area.y + down + down * Math.sin(angle));
    };
    // SVG has no arc that ends where it starts, so one goes by its middle.
    const direction = sweep > 0 ? 1 : 0;
    const stops = [start + sweep / 2, start + sweep].map((degrees) => `A ${at(across, down)} 0 0 ${direction} ${pointAt(degrees)}`);
    return [`M ${pointAt(start)}`, ...stops, ...(Math.abs(sweep) >= 360 ? ["Z"] : [])].join(" ");
}

// Its points as they are, or with a Stretch in the middle of the area. A path without a width or height, such as a straight line, has nothing to
// scale there.
function pathIn({ numbers, commands, stretch }, area, at) {
    const [left, top, right, bottom] = numbers;
    const across = right > left ? area.width / (right - left) : null;
    const down = bottom > top ? area.height / (bottom - top) : null;
    const known = [across, down].filter((scale) => scale !== null);
    const [scaleX, scaleY] = {
        None: () => [1, 1],
        Fill: () => [across ?? 1, down ?? 1],
        Uniform: () => Array(2).fill(known.length > 0 ? Math.min(...known) : 1),
        UniformToFill: () => Array(2).fill(known.length > 0 ? Math.max(...known) : 1),
    }[stretch]();
    const isMoved = stretch !== "None";
    const x = isMoved ? area.x + area.width / 2 - (left + right) / 2 * scaleX : 0;
    const y = isMoved ? area.y + area.height / 2 - (top + bottom) / 2 * scaleY : 0;
    let index = 4;
    return [...commands].map((command) => {
        const points = Array.from({ length: numbersOfCommand[command] / 2 }, () => at(x + numbers[index++] * scaleX, y + numbers[index++] * scaleY));
        return [command, ...points].join(" ");
    }).join(" ");
}

// What a GraphicsView's C# drew, step by step (RecordingCanvas.cs). The browser makes the picture as large as the control.
function renderDrawing(node) {
    const { element: target } = node;
    const [size, ...steps] = (attribute(node, "Drawing") ?? "").split("\n");
    const [width, height] = size.split(" ").map(Number);
    if (!Number.isFinite(width) || !Number.isFinite(height)) {
        console.warn(`Watchious: unknown Drawing value ${size} on ${node.type}`);
        return;
    }
    target.style.setProperty("--own-width", `${width}px`);
    target.style.setProperty("--own-height", `${height}px`);
    target.picture.setAttribute("viewBox", `0 0 ${width} ${height}`);

    // Everything after a transform or a clip is in a group with it, until the restore.
    const all = svgElement("g");
    const saved = [];
    let group = all;
    const enter = (attributes) => {
        const inner = svgElement("g", attributes);
        group.append(inner);
        group = inner;
    };
    for (const [index, step] of steps.entries()) {
        const [kind, ...parts] = step.split("\t");
        const id = `drawing-${node.id}-${index}`;
        switch (kind) {
            case "save":
                saved.push(group);
                break;
            case "restore":
                group = saved.pop() ?? all;
                break;
            case "transform":
                enter({ transform: `matrix(${parts[0]})` });
                break;
            case "clip": {
                const clip = svgElement("clipPath", { id });
                const { d, isNonzero } = pathOf(node, parts[0]);
                clip.append(svgElement("path", { d, "clip-rule": isNonzero ? "nonzero" : "evenodd" }));
                group.append(clip);
                enter({ "clip-path": `url(#${id})` });
                break;
            }
            case "fill":
                group.append(...filledForm(node, id, parts));
                break;
            case "line":
                group.append(drawnLine(node, parts));
                break;
            case "text":
                group.append(drawnText(node, parts));
                break;
            default:
                console.warn(`Watchious: unknown Drawing value ${step} on ${node.type}`);
        }
    }
    target.picture.replaceChildren(all);
}

function svgElement(name, attributes = {}) {
    const created = document.createElementNS("http://www.w3.org/2000/svg", name);
    for (const [attributeName, value] of Object.entries(attributes)) {
        created.setAttribute(attributeName, value);
    }
    return created;
}

function pathOf(node, value) {
    const geometry = geometryOf(node, value);
    return { d: outlineOf({ ...geometry, stretch: "None" }, 0, 0, 0), isNonzero: geometry.kind === "Nonzero" };
}

function filledForm(node, id, [opacity, brush, area, form]) {
    const parsed = parseBackground(brush.split(" "));
    if (!parsed) {
        console.warn(`Watchious: unknown Drawing value ${brush} on ${node.type}`);
        return [];
    }
    const [x = 0, y = 0, width = 0, height = 0] = area === "" ? [] : area.split(" ").map(Number);
    const { value, definitions } = paintOf(parsed, id, { x, y, width, height });
    const { d, isNonzero } = pathOf(node, form);
    return [...definitions, svgElement("path", { d, "fill-rule": isNonzero ? "nonzero" : "evenodd", fill: value, opacity: opacity || 1 })];
}

function drawnLine(node, [opacity, color, pen, form]) {
    const [width, cap, join, miterLimit, dashOffset, ...dashes] = pen.split(" ");
    return svgElement("path", {
        d: pathOf(node, form).d,
        fill: "none",
        stroke: cssColor(color),
        opacity: opacity || 1,
        "stroke-width": width,
        "stroke-linecap": cap.toLowerCase(),
        "stroke-linejoin": join.toLowerCase(),
        "stroke-miterlimit": miterLimit,
        "stroke-dashoffset": dashOffset,
        "stroke-dasharray": dashes.join(" ") || "none",
    });
}

function drawnText(node, [opacity, color, font, family, place, text]) {
    const [size, weight] = font.split(" ");
    const parts = place.split(" ");
    // C# sends a new line as this, as a line of its own is another step.
    const content = text.replaceAll("\u2028", "\n");
    const look = (target) => {
        target.classList.add("drawn-text");
        Object.assign(target.style, { fontSize: `${size}px`, fontWeight: weight, fontFamily: family === "" ? "" : familyOf(family, node) });
        target.textContent = content;
        return target;
    };
    if (parts.length === 3) {
        const [x, y, horizontal] = parts;
        const anchor = { Left: "start", Center: "middle", Right: "end" }[horizontal];
        return look(svgElement("text", { x, y, "text-anchor": anchor, fill: cssColor(color), opacity: opacity || 1 }));
    }
    const [x, y, width, height, horizontal, vertical] = parts;
    const box = svgElement("foreignObject", { x, y, width, height, opacity: opacity || 1 });
    const words = look(element("div", "drawn-box"));
    Object.assign(words.style, {
        color: cssColor(color),
        textAlign: horizontal.toLowerCase(),
        alignContent: { Top: "start", Center: "center", Bottom: "end" }[vertical],
    });
    box.append(words);
    return box;
}

// A Chart: C# says where everything is, as parts of the area of the marks (ChartDrawing.cs). How much of the control that area takes depends on
// the values beside and below it.
function renderChart(node) {
    const { element: target } = node;
    const [reach, ...marks] = (attribute(node, "Marks") ?? "0").split("\n");
    const labelsOf = (name) => (attribute(node, name) ?? "").split("\n").filter(Boolean).map((line) => {
        const [place, hasLine, text] = line.split("\t");
        const label = element("span", "chart-text");
        label.textContent = text;
        return { place: Number(place), hasLine: hasLine === "1", label };
    });
    const notes = marks.map((mark) => mark.split("\t")).filter(([kind]) => kind === "note").map(([, axis, place, text]) => {
        const label = element("span", "chart-text note");
        label.textContent = text;
        return { isAcross: axis === "y", place: Number(place), label };
    });
    node.chart = {
        reach: Number(reach),
        marks: marks.filter((mark) => !mark.startsWith("note\t")).map((mark) => mark.split("\t")),
        x: labelsOf("XLabels"),
        y: labelsOf("YLabels"),
        notes,
    };
    target.replaceChildren(target.picture, ...[...node.chart.x, ...node.chart.y, ...notes].map(({ label }) => label));
}

// Once it has its place, as its lines and texts are as large in any size.
function drawChart(node) {
    const { picture, offsetWidth: width = 0, offsetHeight: height = 0 } = node.element;
    const { reach, marks, x: xLabels, y: yLabels, notes } = node.chart;
    const gap = 4;
    const widthOf = ({ label }) => label.offsetWidth ?? 0;
    const heightOf = ({ label }) => label.offsetHeight ?? 0;
    const largest = (labels, sizeOf) => Math.max(0, ...labels.map(sizeOf));
    // The values of the Y axis are at the right, in the middle of their lines, those of the X axis below.
    const half = largest(yLabels, heightOf) / 2;
    const area = { left: reach, top: Math.max(reach, half) };
    area.right = width - largest(yLabels, (label) => widthOf(label) + gap) - reach;
    area.bottom = height - Math.max(largest(xLabels, heightOf) + reach, half);
    area.width = area.right - area.left;
    area.height = area.bottom - area.top;
    if (area.width <= 0 || area.height <= 0) {
        picture.replaceChildren();
        return;
    }

    const place = (item, left, top) => Object.assign(item.label.style, { left: `${left}px`, top: `${top}px` });
    // Each in the middle below its place, but not beyond the ends of the axis.
    const end = yLabels.length > 0 ? area.right : width;
    const startOf = (item) => Math.max(Math.min(area.left + item.place * area.width - widthOf(item) / 2, end - widthOf(item)), 0);
    const shownX = thinned(xLabels, (first, second) => startOf(second) - startOf(first) >= widthOf(first) + 2 * gap);
    const shownY = thinned(yLabels, (first, second) => Math.abs(first.place - second.place) * area.height >= heightOf(first));
    for (const item of [...xLabels, ...yLabels]) {
        item.label.style.visibility = shownX.includes(item) || shownY.includes(item) ? "" : "hidden";
    }
    const lines = [];
    const addLine = (x1, y1, x2, y2) => lines.push(svgElement("line", { class: "chart-line", x1, y1, x2, y2 }));
    for (const item of shownY) {
        const y = area.top + item.place * area.height;
        place(item, width - widthOf(item), y - heightOf(item) / 2);
        if (item.hasLine) {
            addLine(0, y, area.right + reach, y);
        }
    }
    for (const item of shownX) {
        const x = area.left + item.place * area.width;
        place(item, startOf(item), height - heightOf(item));
        if (item.hasLine) {
            addLine(x, area.top, x, area.bottom);
        }
    }
    for (const note of notes) {
        placeNote(note, area, gap, place);
    }

    // A line that goes along the end of the area is as thick as anywhere else.
    const clip = svgElement("clipPath", { id: `chart-${node.id}` });
    clip.append(svgElement("rect", { x: area.left - reach, y: area.top - reach, width: area.width + 2 * reach, height: area.height + 2 * reach }));
    const group = svgElement("g", { "clip-path": `url(#chart-${node.id})` });
    group.append(...marks.flatMap((mark, index) => drawnMark(node, area, mark, `chart-${node.id}-${index}`)));
    picture.replaceChildren(clip, ...lines, group);
}

// All of them, or every second one, every third one and so on, until they have room beside each other.
function thinned(labels, fits) {
    for (let step = 1; step <= labels.length; step++) {
        const shown = labels.filter((_, index) => index % step === 0);
        if (shown.slice(1).every((label, index) => fits(shown[index], label))) {
            return shown;
        }
    }
    return [];
}

// Above a line from left to right and after one from top to bottom, or on its other side at the end of the chart.
function placeNote(note, area, gap, place) {
    const { offsetWidth: width = 0, offsetHeight: height = 0 } = note.label;
    if (note.isAcross) {
        const y = area.top + note.place * area.height;
        place(note, area.left, y - height - 1 >= 0 ? y - height - 1 : y + 1);
    } else {
        const x = area.left + note.place * area.width;
        place(note, x + gap + width <= area.right ? x + gap : Math.max(x - gap - width, 0), area.top);
    }
}

function drawnMark(node, area, [kind, ...parts], id) {
    const isDimmed = isWithoutFills();
    const brush = parseBackground((kind === "area" ? parts[1] : parts[0] ?? "").split(" "));
    if (!brush || !["area", "line", "bars", "points"].includes(kind)) {
        console.warn(`Watchious: unknown Marks value ${[kind, ...parts].join(" ")} on ${node.type}`);
        return [];
    }
    const { value, definitions } = paintOf(brush, id, { x: area.left, y: area.top, width: area.width, height: area.height });
    const formOf = (geometry) => {
        const at = (x, y) => `${Number(x.toFixed(3))} ${Number(y.toFixed(3))}`;
        return pathIn({ ...geometryOf(node, geometry), stretch: "Fill" }, { x: area.left, y: area.top, width: area.width, height: area.height }, at);
    };
    const numbersOf = (list, size) => {
        const numbers = list.split(" ").map(Number);
        return Array.from({ length: Math.floor(numbers.length / size) }, (_, index) => numbers.slice(index * size, (index + 1) * size));
    };
    switch (kind) {
        case "area":
            // Most of Wear OS's dimmed screen has to stay black.
            return isDimmed ? [] : [...definitions, svgElement("path", { d: formOf(parts[2]), fill: value, opacity: parts[0] })];
        case "line": {
            const width = Number(parts[1]);
            const dashes = parts[2].split(" ").filter(Boolean).map((length) => Number(length) * width);
            return [...definitions, svgElement("path", {
                d: formOf(parts[3]),
                fill: "none",
                stroke: value,
                "stroke-width": isDimmed ? Math.min(width, 2) : width,
                "stroke-linecap": dashes.length > 0 ? "butt" : "round",
                "stroke-linejoin": "round",
                "stroke-dasharray": dashes.join(" ") || "none",
            })];
        }
        case "bars":
            return [...definitions, ...numbersOf(parts[2], 4).map(([left, top, right, bottom]) => {
                const size = { width: (right - left) * area.width, height: (bottom - top) * area.height };
                const inset = isDimmed && Math.min(size.width, size.height) > 1 ? 0.5 : 0;
                return svgElement("rect", {
                    x: area.left + left * area.width + inset,
                    y: area.top + top * area.height + inset,
                    width: size.width - 2 * inset,
                    height: size.height - 2 * inset,
                    rx: Math.min(Number(parts[1]), size.width / 2, size.height / 2),
                    ...(isDimmed ? { fill: "none", stroke: value } : { fill: value }),
                });
            })];
        default:
            return [...definitions, ...numbersOf(parts[2], 2).map(([x, y]) => svgElement("circle", {
                cx: area.left + x * area.width,
                cy: area.top + y * area.height,
                r: Number(parts[1]) / 2,
                fill: value,
            }))];
    }
}

// The animations that run now.
const moves = new Set();

function play(target, keyframes, { seconds, easing }, onEnd = () => {}) {
    const move = target.animate(keyframes, { duration: seconds * 1000, easing });
    move.target = target;
    moves.add(move);
    move.onfinish = () => {
        moves.delete(move);
        onEnd();
    };
    return move;
}

function stopMoves() {
    for (const move of [...moves]) {
        move.finish();
        move.onfinish();
    }
}

// The controls in the tree and visible, since the last time the page was drawn.
let shownNodes = new Set();
// Pictures of the controls that have left, for as long as that takes.
const leavingBoxes = new Set();
// The labels whose digits roll to another text.
const rollingLabels = [];

// How controls come and go (View.Transition in C#), and those beside them make room. This is before the page is drawn again, and what
// it returns is for afterwards.
function startMoves() {
    if (root.element.animate === undefined) {
        return () => {};
    }

    const lastNodes = shownNodes;
    shownNodes = new Set([...nodes.values()].filter(isVisible));
    const isMoving = (node, others) => canMove() && node.attributes.has("Transition") && others.has(containerOf(node));
    const coming = [...shownNodes].filter((node) => !lastNodes.has(node) && isMoving(node, lastNodes));
    const leaving = [...lastNodes].filter((node) => !shownNodes.has(node) && isMoving(node, shownNodes)).map((node) => {
        const box = boxOf(node);
        return { node, container: box.parentNode, picture: box.cloneNode(true) };
    });
    const hasChanged = coming.length + leaving.length > 0;
    // Where the controls are on their way, but not how those that come look.
    const [ways, looks] = [[...moves].filter((move) => move.isWay), [...moves].filter((move) => !move.isWay)];
    looks.forEach((move) => (move.effect.target = null));
    const places = hasChanged ? placesOf(lastNodes) : null;
    ways.forEach((move) => (move.effect.target = null));

    return () => {
        if (hasChanged) {
            const animation = animationOf((coming[0] ?? leaving[0].node)) ?? springOf();
            const newPlaces = placesOf(shownNodes);
            ways.forEach((move) => {
                move.cancel();
                moves.delete(move);
            });
            showWays(root, places, newPlaces, animation, [0, 0]);
            leaving.forEach((left) => leave(left, places.get(left.node)));
            coming.forEach((node) => play(boxOf(node), [{ ...lookOutside(node, -1), offset: 0 }], animationOf(node) ?? springOf()));
        } else {
            ways.forEach((move) => (move.effect.target = move.target));
        }
        looks.forEach((move) => (move.effect.target = move.target));
        rollingLabels.splice(0).forEach(rollDigits);
    };
}

// A Grid's cells are in the Grid itself.
function containerOf(node) {
    return node.parent?.type === "GridRow" ? node.parent.parent : node.parent;
}

// With the row of a List around it.
function boxOf(node) {
    return node.wrapper ?? node.element;
}

function placesOf(shown) {
    const boxes = [...shown].filter((node) => node !== root && node.element.style && boxOf(node).isConnected);
    return new Map(boxes.map((node) => [node, boxOf(node).getBoundingClientRect()]));
}

// From where a control was to where it is now. What is in it goes along, and has only its own way on top of that.
function showWays(node, places, newPlaces, animation, containersWay) {
    const [from, to] = [places.get(node), newPlaces.get(node)];
    let way = containersWay;
    if (from?.width > 0 && to?.width > 0) {
        way = [from.left + from.width / 2 - to.left - to.width / 2, from.top + from.height / 2 - to.top - to.height / 2];
        const [x, y] = [way[0] - containersWay[0], way[1] - containersWay[1]];
        if (Math.hypot(x, y) > 0.5) {
            play(boxOf(node), [{ translate: `${x}px ${y}px`, composite: "add", offset: 0 }], animation).isWay = true;
        }
    }
    node.children.forEach((child) => showWays(child, places, newPlaces, animation, way));
}

// How a control looks before it has come from where the layout starts, or after it has left at the other side. The rows of a List only fade, as on both watches.
function lookOutside(node, side) {
    const kinds = isInList(node) ? ["Opacity"] : node.transitions;
    return {
        ...(kinds.includes("Opacity") ? { opacity: 0 } : {}),
        ...(kinds.includes("Scale") ? { scale: 0 } : {}),
        ...(kinds.includes("Slide") ? { translate: `${(isRightToLeft(node) ? -side : side) * 100}% 0` } : {}),
    };
}

function leave({ node, container, picture }, place) {
    if (!place || !container.isConnected) {
        return;
    }
    picture.classList.add("leaving");
    picture.inert = true;
    Object.assign(picture.style, { left: "0", top: "0", width: `${place.width}px`, height: `${place.height}px` });
    leavingBoxes.add(picture);
    container.append(picture);
    const now = picture.getBoundingClientRect();
    picture.style.left = `${place.left - now.left}px`;
    picture.style.top = `${place.top - now.top}px`;
    play(picture, [{ ...lookOutside(node, 1), offset: 1 }], animationOf(node) ?? springOf(), () => {
        leavingBoxes.delete(picture);
        picture.remove();
    });
}

// The changed part of a text rolls up to a larger number and down to a smaller one, as on both watches.
function rollDigits({ node, span, from, to }) {
    const isOneLine = () => span.getBoundingClientRect().height < 2 * parseFloat(getComputedStyle(span).fontSize);
    if (!canMove() || !span.isConnected || span.childElementCount > 0 || !isOneLine()) {
        return;
    }
    const shorter = Math.min(from.length, to.length);
    let start = 0;
    while (start < shorter && from[start] === to[start]) {
        start++;
    }
    let end = 0;
    while (end < shorter - start && from.at(-1 - end) === to.at(-1 - end)) {
        end++;
    }
    const rolling = element("span", "rolling");
    const [oldPart, newPart] = [element("span", "old"), element("span")];
    oldPart.textContent = from.slice(start, from.length - end);
    oldPart.setAttribute("aria-hidden", "true");
    newPart.textContent = to.slice(start, to.length - end);
    rolling.append(newPart, oldPart);
    span.replaceChildren(to.slice(0, start), rolling, to.slice(to.length - end));

    const animation = animationOf(node) ?? springOf();
    const side = numberIn(to) < numberIn(from) ? -1 : 1;
    play(newPart, [{ translate: `0 ${side * 50}%`, opacity: 0, offset: 0 }], animation);
    play(oldPart, [{ translate: `0 ${side * -50}%`, opacity: 0, offset: 1 }], animation, () => {
        if (rolling.parentNode === span) {
            span.textContent = to;
        }
    });
}

// Its digits as one number, which is enough to tell which one of two times or prices is larger.
function numberIn(text) {
    // Also Arabic ones, whose minus comes after a mark that isn't shown.
    const digits = Number(text.replace(/[\u0660-\u0669\u06F0-\u06F9]/g, (digit) => digit.charCodeAt(0) % 16).replace(/\D/g, ""));
    return /^[\s\p{Cf}]*[-\u2212]/u.test(text) ? -digits : digits;
}
