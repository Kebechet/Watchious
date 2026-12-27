"use strict";

// The app's complications (Watchious.Glance) beside the watch, as the watch faces of its platform show them: on Wear OS each type that the
// project names, and on an Apple Watch the places that the types come to (ComplicationWidget.swift). What stands in a place is as in
// ComplicationAnswer.java and ComplicationView.swift; a watch face has its own colors and shapes for it.
window.watchiousComplications = (() => {
    const container = document.getElementById("complications");
    const shown = new Map();
    const placeNames = {
        ShortText: "Short text", LongText: "Long text", RangedValue: "Ranged value", GoalProgress: "Goal progress", Icon: "Icon",
        Circular: "Circular", Corner: "Corner", Rectangular: "Rectangular", Inline: "Inline",
    };
    let tap = () => {};

    // Data is what the watch keeps of it (ComplicationData.cs), as text.
    function show({ id, platform, types, data }) {
        const key = `${platform} ${id}`;
        if (!shown.has(key)) {
            const heading = part("h3", "");
            heading.textContent = title(id);
            const places = part("div", "places");
            shown.set(key, { element: part("section", "complication", heading, places), places });
            // In the order of the alphabet, as each comes when its provider has answered.
            container.append(...[...shown.keys()].sort().map((name) => shown.get(name).element));
        }
        Object.assign(shown.get(key), { id, platform, types, entries: JSON.parse(data).entries, times: [], current: undefined });
        container.hidden = false;
        refresh();
    }

    function refresh() {
        const now = Date.now();
        for (const complication of shown.values()) {
            const current = complication.entries.findLast((entry) => (entry.start ?? 0) <= now) ?? null;
            if (current !== complication.current) {
                draw(complication, current);
            }
            for (const { element, text } of complication.times) {
                element.textContent = read(text, complication.platform, now);
            }
        }
    }

    function draw(complication, entry) {
        complication.current = entry;
        complication.times = [];
        const { platform, types, places } = complication;
        places.replaceChildren(...placesOf(platform, types).map((name) => {
            const button = part("button", `place ${platform} ${name.toLowerCase()}`);
            button.type = "button";
            button.title = entry === null ? `${placeNames[name]}: nothing to show at this time` : placeNames[name];
            if (entry !== null) {
                button.append(...contentOf(name, complication, entry));
                button.onclick = () => tap(entry.route ?? null);
                if (entry.description) {
                    button.setAttribute("aria-label", entry.description);
                }
            }
            return button;
        }));
    }

    function placesOf(platform, types) {
        if (platform === "wearos") {
            return types;
        }
        const hasOne = (...wanted) => wanted.some((type) => types.includes(type));
        return [
            ...(hasOne("ShortText", "RangedValue", "GoalProgress", "Icon") ? ["Circular", "Corner"] : []),
            ...(hasOne("LongText") ? ["Rectangular"] : []),
            ...(hasOne("ShortText", "LongText") ? ["Inline"] : []),
        ];
    }

    function contentOf(place, { id, platform, types, times }, entry) {
        const text = (value, className) => {
            const element = part("span", className);
            element.dir = "auto";
            if (value.end === undefined && value.start === undefined) {
                element.textContent = value.text;
            } else {
                times.push({ element, text: value });
            }
            return element;
        };
        const icon = () => iconOf(platform, entry);
        const heading = () => text(entry.title ?? { text: title(id) }, "title");
        const short = () => text(entry.text, "text");
        const long = () => text(entry.longText ?? entry.text, "long-text");
        // The icon, or without one the title, above the text.
        const lines = () => [icon() ?? (entry.title ? heading() : null), short()].filter(Boolean);
        const isGoal = place === "GoalProgress" || (platform === "watchos" && types.includes("GoalProgress"));
        const hasValue = entry.value !== undefined && (isGoal || types.includes("RangedValue"));
        const from = isGoal ? 0 : entry.from ?? 0;
        const part01 = hasValue ? Math.min(Math.max((entry.value - from) / (entry.through - from), 0), 1) : 0;

        switch (place) {
            case "ShortText":
                return lines();
            case "LongText":
                return [icon(), part("span", "column", ...(entry.title ? [heading()] : []), long())].filter(Boolean);
            case "RangedValue":
            case "GoalProgress":
                return [ring(part01, !isGoal), ...lines()];
            case "Icon":
                return [icon() ?? iconOf(platform, { materialIcon: "Apps" })];
            case "Circular":
                if (hasValue) {
                    return isGoal ? [ring(part01, false), ...lines()] : [ring(part01, true), short(), icon()].filter(Boolean);
                }
                return types.includes("ShortText") ? lines() : [icon() ?? short()];
            case "Corner": {
                const label = hasValue ? [short(), bar(part01)] : icon() && types.includes("ShortText") ? [short()] : [];
                return [icon() ?? short(), ...(label.length > 0 ? [part("span", "label", ...label)] : [])];
            }
            case "Rectangular":
                return [part("span", "row", ...[icon(), heading()].filter(Boolean)), long(), ...(hasValue ? [bar(part01)] : [])];
            default:
                return [icon(), types.includes("LongText") ? long() : short()].filter(Boolean);
        }
    }

    // The same order as on the watch: the app's image, the platform's own icon, the shared one.
    function iconOf(platform, entry) {
        if (entry.image) {
            const picture = part("span", "icon picture");
            picture.style.maskImage = `url("images/${encodeURIComponent(entry.image)}")`;
            return picture;
        }
        return window.watchiousIcons.glyph(platform, { ownName: platform === "watchos" ? entry.appleSymbol : entry.materialIcon, icon: entry.icon });
    }

    // Open: with a gap at the bottom, for a value between two others.
    function ring(filled, isOpen) {
        const length = isOpen ? 75 : 100;
        const picture = document.createElementNS("http://www.w3.org/2000/svg", "svg");
        picture.setAttribute("viewBox", "0 0 100 100");
        picture.setAttribute("class", isOpen ? "ring open" : "ring");
        for (const [name, share] of [["track", 1], ["filled", filled]].filter(([, share]) => share > 0)) {
            const circle = document.createElementNS(picture.namespaceURI, "circle");
            const attributes = { class: name, cx: 50, cy: 50, r: 45, pathLength: 100, "stroke-dasharray": `${length * share} 100` };
            Object.entries(attributes).forEach(([attribute, value]) => circle.setAttribute(attribute, value));
            picture.append(circle);
        }
        return picture;
    }

    function bar(filled) {
        const inner = part("span", "filled");
        inner.style.width = `${filled * 100}%`;
        return part("span", "bar", inner);
    }

    // The time that is left until the end, or has passed since the start, in the place of {0}.
    function read({ text, end, start }, platform, now) {
        const seconds = Math.max(0, end === undefined ? Math.floor((now - start) / 1000) : Math.ceil((end - now) / 1000));
        return text.replace("{0}", () => (platform === "wearos" ? wearTime(seconds) : appleTime(seconds)));
    }

    function wearTime(seconds) {
        const [days, hours, minutes] = [Math.floor(seconds / 86400), Math.floor(seconds / 3600), Math.floor(seconds / 60)];
        return days > 0 ? `${days}d ${hours % 24}h` : hours > 0 ? `${hours}:${two(minutes % 60)}` : `${two(minutes)}:${two(seconds % 60)}`;
    }

    function appleTime(seconds) {
        const [hours, minutes] = [Math.floor(seconds / 3600), Math.floor(seconds / 60)];
        return hours > 0 ? `${hours}:${two(minutes % 60)}:${two(seconds % 60)}` : `${minutes}:${two(seconds % 60)}`;
    }

    function two(number) {
        return String(number).padStart(2, "0");
    }

    // The title is in the project, which the app doesn't read: "Heart rate" for heart_rate.
    function title(id) {
        return (id[0].toUpperCase() + id.slice(1)).replaceAll("_", " ");
    }

    function part(tag, className, ...children) {
        const created = document.createElement(tag);
        created.className = className;
        created.append(...children);
        return created;
    }

    window.setInterval(refresh, 1000);
    return { show, onTap: (listener) => (tap = listener) };
})();
