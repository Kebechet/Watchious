"use strict";

// The app's complications and cards (Watchious.Glance) beside the watch.
//
// Complications are as the watch faces of its platform show them: on Wear OS each type that the project names, and on an Apple Watch the
// places that the types come to (ComplicationWidget.swift). What stands in a place is as in ComplicationAnswer.java and
// ComplicationView.swift; a watch face has its own colors and shapes for it. Cards are Tiles as in CardTile.kt, or in the Smart Stack as in
// GlanceCardWidget.swift.
window.watchiousGlance = (() => {
    const complications = { container: document.getElementById("complications"), shown: new Map(), className: "complication", draw: drawPlaces };
    const cards = { container: document.getElementById("cards"), shown: new Map(), className: "glance-card", draw: drawCard };
    const placeNames = {
        ShortText: "Short text", LongText: "Long text", RangedValue: "Ranged value", GoalProgress: "Goal progress", Icon: "Icon",
        Circular: "Circular", Corner: "Corner", Rectangular: "Rectangular", Inline: "Inline",
    };
    let tap = () => {};

    // Data is what the watch keeps of it (ComplicationData.cs, GlanceCardData.cs), as text.
    function show({ container, shown, className, draw }, { id, platform, types, data }) {
        const key = `${platform} ${id}`;
        if (!shown.has(key)) {
            const heading = part("h3", "");
            heading.textContent = title(id);
            const places = part("div", "places");
            shown.set(key, { element: part("section", className, heading, places), places, draw });
            // In the order of the alphabet, as each comes when its provider has answered.
            container.append(...[...shown.keys()].sort().map((name) => shown.get(name).element));
        }
        // From Wear OS's own complications a countdown has two digits at its start, and days.
        const format = shown === complications.shown && platform === "wearos" ? wearTime : countedTime;
        Object.assign(shown.get(key), { id, platform, types, format, entries: JSON.parse(data).entries, times: [], current: undefined });
        container.hidden = false;
        refresh();
    }

    function refresh() {
        const now = Date.now();
        for (const item of [...complications.shown.values(), ...cards.shown.values()]) {
            const current = item.entries.findLast((entry) => (entry.start ?? 0) <= now) ?? null;
            if (current !== item.current) {
                item.current = current;
                item.times = [];
                item.draw(item, current);
            }
            for (const { element, text } of item.times) {
                element.textContent = read(text, item.format, now);
            }
        }
    }

    function drawPlaces(complication, entry) {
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
        const icon = () => iconOf(platform, entry);
        const heading = () => textOf(entry.title ?? { text: title(id) }, "title", times);
        const short = () => textOf(entry.text, "text", times);
        const long = () => textOf(entry.longText ?? entry.text, "long-text", times);
        // The icon, or without one the title, above the text.
        const lines = () => [icon() ?? (entry.title ? heading() : null), short()].filter(Boolean);
        const isGoal = place === "GoalProgress" || (platform === "watchos" && types.includes("GoalProgress"));
        const hasValue = entry.value !== undefined && (isGoal || types.includes("RangedValue"));
        const from = isGoal ? 0 : entry.from ?? 0;
        const part01 = hasValue ? shareOf(entry.value, from, entry.through) : 0;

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

    function drawCard({ platform, places, times }, card) {
        if (card === null) {
            places.replaceChildren(part("p", "empty", "Nothing to show at this time"));
            return;
        }
        const isTile = platform === "wearos";
        const heading = textOf(card.title, "title", times);
        // With a ring, the icon is in it.
        const icon = card.value === undefined ? iconOf(platform, card) : null;
        const top = isTile ? [] : [part("span", "row", ...(icon ? [icon] : []), heading)];
        const content = part("button", "content", ...top, ...contentOfCard(platform, card, times));
        content.type = "button";
        content.onclick = () => tap(card.route ?? null);
        if (card.description) {
            content.setAttribute("aria-label", card.description);
        }
        const buttons = (card.buttons ?? []).map((button) => {
            const created = part("button", "action", iconOf(platform, button) ?? textOf(button, "text", times));
            created.type = "button";
            created.title = button.text;
            created.setAttribute("aria-label", button.text);
            created.onclick = () => tap(button.route);
            return created;
        });
        const actions = buttons.length > 0 ? [part("div", `actions count-${buttons.length}`, ...buttons)] : [];
        places.replaceChildren(isTile ? part("div", "tile", heading, content, ...actions) : part("div", "smart-stack", content, ...actions));
    }

    function contentOfCard(platform, card, times) {
        // A number is larger than a longer text, as in CardTile.kt.
        const valueClass = (card.valueText?.text.length ?? 0) > 8 ? "text long" : "text";
        const texts = [[card.valueText, valueClass], [card.body, "body"]].filter(([text]) => text !== undefined)
            .map(([text, className]) => textOf(text, className, times));
        if (card.value !== undefined) {
            const icon = iconOf(platform, card);
            const share = shareOf(card.value, card.from, card.through);
            return [part("span", "value", part("span", "ring-box", ring(share, false), ...(icon ? [icon] : [])), part("span", "column", ...texts))];
        }
        if (card.rows !== undefined) {
            return card.rows.map((row) => part("span", "row of-rows", ...[
                iconOf(platform, row), textOf(row.text, "text", times), row.value && textOf(row.value, "row-value", times),
            ].filter(Boolean)));
        }
        const icon = platform === "wearos" ? iconOf(platform, card) ?? (texts.length === 0 ? iconOf(platform, { materialIcon: "Apps" }) : null) : null;
        const parts = [...(icon ? [icon] : []), ...texts];
        return parts.length > 0 ? [part("span", "row", ...parts)] : [];
    }

    function textOf(value, className, times) {
        const element = part("span", className);
        element.dir = "auto";
        if (value.end === undefined && value.start === undefined) {
            element.textContent = value.text;
        } else {
            times.push({ element, text: value });
        }
        return element;
    }

    function shareOf(value, from, through) {
        return Math.min(Math.max((value - from) / (through - from), 0), 1);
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
    function read({ text, end, start }, format, now) {
        const seconds = Math.max(0, end === undefined ? Math.floor((now - start) / 1000) : Math.ceil((end - now) / 1000));
        return text.replace("{0}", () => format(seconds));
    }

    function wearTime(seconds) {
        const [days, hours, minutes] = [Math.floor(seconds / 86400), Math.floor(seconds / 3600), Math.floor(seconds / 60)];
        return days > 0 ? `${days}d ${hours % 24}h` : hours > 0 ? `${hours}:${two(minutes % 60)}` : `${two(minutes)}:${two(seconds % 60)}`;
    }

    function countedTime(seconds) {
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
    return {
        showComplication: (complication) => show(complications, complication),
        showCard: (card) => show(cards, card),
        onTap: (listener) => (tap = listener),
    };
})();
