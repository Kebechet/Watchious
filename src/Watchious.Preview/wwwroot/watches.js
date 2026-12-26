"use strict";

// One page of the app on several watches, with their normal and their largest text, side by side. Each of them is a preview page of its own
// (index.html?frame=true), with an app of its own. What else the address says, such as ?ambient=true or ?language=sk, is for all of them.

const settings = new URLSearchParams(location.search);
const platform = settings.get("platform") === "watchos" ? "watchos" : "wearos";
// An empty text size is the watch's own.
const usual = {
    wearos: { watches: "small,large,square", textSizes: ",Largest" },
    watchos: { watches: "40mm,46mm,ultra4", textSizes: ",AX3" },
}[platform];
const [watches, textSizes] = ["watches", "textSizes"].map((name) => (settings.get(name) ?? usual[name]).split(","));

const addressWith = (path, changes) => {
    const changed = new URLSearchParams(settings);
    for (const [name, value] of Object.entries(changes)) {
        if (value) {
            changed.set(name, value);
        } else {
            changed.delete(name);
        }
    }
    return `${path}?${changed}`;
};

for (const name of ["wearos", "watchos"]) {
    const link = document.getElementById(name);
    link.classList.toggle("active", name === platform);
    link.href = addressWith("watches", { platform: name, watches: "", textSizes: "" });
}
document.getElementById("one-watch").href = addressWith("./", { watches: "", textSizes: "" });

const form = document.getElementById("page");
form.elements.route.value = settings.get("route") ?? "";
form.onsubmit = (event) => {
    event.preventDefault();
    location.href = addressWith("watches", { route: form.elements.route.value });
};

const container = document.getElementById("watches");
container.style.gridTemplateColumns = `repeat(${watches.length}, auto)`;
for (const textSize of textSizes) {
    for (const watch of watches) {
        const figure = document.createElement("figure");
        const frame = document.createElement("iframe");
        const caption = document.createElement("figcaption");
        frame.src = addressWith("./", { frame: "true", watch, textSize, watches: "", textSizes: "" });
        frame.onload = () => {
            const page = frame.contentDocument;
            const names = ["watches", "text-sizes"].map((id) => page.getElementById(id).selectedOptions[0].textContent);
            caption.textContent = names.join(", ");
            frame.title = caption.textContent;
            // It gets larger when it shows an error of the app.
            const stage = page.querySelector(".stage");
            new frame.contentWindow.ResizeObserver(() => {
                frame.width = stage.offsetWidth;
                frame.height = stage.offsetHeight;
            }).observe(stage);
        };
        figure.append(frame, caption);
        container.append(figure);
    }
}
