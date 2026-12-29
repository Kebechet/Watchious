"use strict";

// The icons of both watches, for preview.js and glance.js.
window.watchiousIcons = (() => {
    // The shared icons (Watchious.Controls.Icon) as Material icons, which stand in for the SF Symbols in the watchOS frame too: Apple's
    // license allows those only on its own platforms.
    const materialIcons = {
        Heart: "favorite", Star: "star", Bell: "notifications", Home: "home", Person: "person", Settings: "settings",
        Info: "info", Warning: "warning", Search: "search", Lock: "lock", Plus: "add", Minus: "remove", Checkmark: "check",
        Close: "close", Edit: "edit", Delete: "delete", Refresh: "refresh", Share: "share", ChevronLeft: "chevron_left",
        ChevronRight: "chevron_right", ChevronUp: "keyboard_arrow_up", ChevronDown: "keyboard_arrow_down",
        ChevronBackward: "keyboard_arrow_left", ChevronForward: "keyboard_arrow_right",
        Play: "play_arrow", Pause: "pause", Stop: "stop", Microphone: "mic", Speaker: "volume_up", Music: "music_note",
        Phone: "call", Message: "chat", Location: "location_on", Calendar: "calendar_today", Clock: "schedule",
        Timer: "timer", Alarm: "alarm", Run: "directions_run", Walk: "directions_walk", Bike: "directions_bike",
        Swim: "pool", Dumbbell: "fitness_center", Flame: "local_fire_department", Bolt: "bolt", Drop: "water_drop",
        Moon: "bedtime", Sun: "wb_sunny", Battery: "battery_full", Wifi: "wifi", List: "list",
    };

    // Compose's name of a Material icon as the font's: DirectionsRun as directions_run, Battery5Bar as battery_5_bar, AddAPhoto as
    // add_a_photo, and _3dRotation (a Kotlin name can't start with a digit) as 3d_rotation.
    function materialIconName(composeName) {
        return oddIconNames[composeName] ?? composeName
            .replace(/([a-z])([A-Z0-9])/g, "$1_$2")
            .replace(/([0-9A-Z])([A-Z])/g, "$1_$2")
            .replace(/^_/, "")
            .toLowerCase();
    }

    const oddIconNames = {
        Co2: "co2", Crop169: "crop_16_9", Crop32: "crop_3_2", Crop54: "crop_5_4", Crop75: "crop_7_5", Grid3x3: "grid_3x3", Grid4x4: "grid_4x4",
        StarBorderPurple500: "star_border_purple500", StarPurple500: "star_purple500",
    };

    // These icons are in the font twice, one on top of the other, and Windows leaves out what two outlines of a letter cover. Here is each once,
    // as a path, until Google's font is right: https://github.com/google/material-design-icons/issues/1034
    const iconPaths = {
        list: "M3.98 12.98C4.55 12.98 5.02 12.56 5.02 12C5.02 11.44 4.55 11.02 3.98 11.02C3.47 11.02 3 11.44 3 12C3 12.56 3.47 12.98 3.98 12.98ZM3.98 17.02C4.55 17.02 5.02 16.55 5.02 15.98C5.02 15.47 4.55 15 3.98 15C3.47 15 3 15.47 3 15.98C3 16.55 3.47 17.02 3.98 17.02ZM3.98 9C4.55 9 5.02 8.53 5.02 8.02C5.02 7.45 4.55 6.98 3.98 6.98C3.47 6.98 3 7.45 3 8.02C3 8.53 3.47 9 3.98 9ZM8.02 12.98H20.02C20.53 12.98 21 12.56 21 12C21 11.44 20.53 11.02 20.02 11.02H8.02C7.45 11.02 6.98 11.44 6.98 12C6.98 12.56 7.45 12.98 8.02 12.98ZM8.02 17.02H20.02C20.53 17.02 21 16.55 21 15.98C21 15.47 20.53 15 20.02 15H8.02C7.45 15 6.98 15.47 6.98 15.98C6.98 16.55 7.45 17.02 8.02 17.02ZM6.98 8.02C6.98 8.53 7.45 9 8.02 9H20.02C20.53 9 21 8.53 21 8.02C21 7.45 20.53 6.98 20.02 6.98H8.02C7.45 6.98 6.98 7.45 6.98 8.02Z",
        timeline: "M23.02 8.02C23.02 9.09 22.08 9.98 21 9.98C20.81 9.98 20.67 9.98 20.48 9.94L16.92 13.5C16.97 13.64 17.02 13.83 17.02 14.02C17.02 15.09 16.08 15.98 15 15.98C13.92 15.98 12.98 15.09 12.98 14.02C12.98 13.83 13.03 13.64 13.08 13.5L10.5 10.92C10.36 10.97 10.17 11.02 9.98 11.02C9.8 11.02 9.66 10.97 9.47 10.92L4.92 15.47C4.97 15.66 5.02 15.8 5.02 15.98C5.02 17.11 4.08 18 3 18C1.92 18 0.98 17.11 0.98 15.98C0.98 14.91 1.92 14.02 3 14.02C3.19 14.02 3.33 14.02 3.52 14.06L8.06 9.52C8.02 9.38 8.02 9.19 8.02 9C8.02 7.92 8.91 6.98 9.98 6.98C11.11 6.98 12 7.92 12 9C12 9.19 12 9.38 11.95 9.52L14.48 12.05C14.62 12 14.81 12 15 12C15.19 12 15.38 12 15.52 12.05L19.08 8.53C19.03 8.34 18.98 8.2 18.98 8.02C18.98 6.89 19.92 6 21 6C22.08 6 23.02 6.89 23.02 8.02Z",
        directions_railway: "M3.98 15.52C3.98 17.44 5.58 18.98 7.5 18.98L6 20.48V21H18V20.48L16.5 18.98C18.42 18.98 20.02 17.44 20.02 15.52V5.02C20.02 1.5 16.41 0.98 12 0.98C7.59 0.98 3.98 1.5 3.98 5.02V15.52ZM12 17.02C10.92 17.02 9.98 16.08 9.98 15C9.98 13.92 10.92 12.98 12 12.98C13.08 12.98 14.02 13.92 14.02 15C14.02 16.08 13.08 17.02 12 17.02ZM18 9.98H6V5.02H18V9.98Z",
    };

    // The shared icons that the watch turns around in a right-to-left layout: Material's AutoMirrored ones and Apple's own choice.
    const turningIcons = {
        wearos: ["ChevronBackward", "ChevronForward", "Speaker", "Message", "Run", "Walk", "Bike", "List"],
        watchos: ["ChevronBackward", "ChevronForward", "Speaker", "Run", "Walk", "Battery", "List"],
    };

    // Its name in the font. MaterialIconFont.cs of the build's image tool has the same ones.
    function nameOf({ ownName, icon }) {
        return ownName ? materialIconName(ownName) : materialIcons[icon] ?? icon;
    }

    // An icon that has a name of the platform's own (an SF Symbol or a Material icon), one of the shared icons, or neither: null. The
    // platform's own name wins, as on the watch. An SF Symbol can't be drawn here: the Material icon or the shared one that the control names
    // too stands in for it, else its name.
    function glyph(platform, { appleSymbol, materialIcon, icon }) {
        const symbol = platform === "watchos" ? appleSymbol : null;
        if (symbol && !materialIcon && !icon) {
            const name = document.createElement("span");
            name.className = "icon symbol-name";
            name.textContent = symbol;
            return name;
        }
        const ownName = platform === "wearos" || symbol ? materialIcon : null;
        if (!ownName && !icon) {
            return null;
        }
        const element = document.createElement("span");
        if (symbol) {
            element.title = symbol;
        }
        element.className = "icon material-icon";
        const name = nameOf({ ownName, icon });
        if (Object.hasOwn(iconPaths, name)) {
            const picture = document.createElementNS("http://www.w3.org/2000/svg", "svg");
            picture.setAttribute("viewBox", "0 0 24 24");
            const path = document.createElementNS(picture.namespaceURI, "path");
            path.setAttribute("d", iconPaths[name]);
            picture.append(path);
            element.append(picture);
        } else {
            element.textContent = name;
        }
        element.classList.toggle("directional", !ownName && turningIcons[platform].includes(icon));
        return element;
    }

    return { glyph, nameOf };
})();
