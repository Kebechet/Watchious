"use strict";

// The Map of Watchious.Controls.Maps: its pins, its lines and the user over a grid, as a Wear OS watch draws it without a key for Google's
// streets (MapSpot.kt, MapCamera.kt and MapSketch.kt). The preview loads nothing from the internet. The mouse moves it, and the wheel, which
// stands in for the crown, zooms.
window.watchiousNativeViews = (() => {
    // Google's zoom levels: at 0 the world is this many points wide, and twice as many at each next one.
    const worldWidth = 256;
    const farthest = 1;
    const closest = 20;
    // Shows some streets around the user.
    const followingZoom = 16;
    // Where the square map of the world ends.
    const lastLatitude = 85.05;
    const unitsPerDegree = 1000000;
    // Around a single place.
    const smallestSpan = 0.01;
    // From the edges to what a region shows, and below the time to a pin.
    const margin = 16;
    const upperMargin = 43;
    // More above them, since each one stands on its place.
    const roomForPins = 15;
    const touchSlop = 8;
    const notchZoom = 0.5;

    const clamp = (value, least, most) => Math.min(Math.max(value, least), most);
    const scaleOf = (zoom) => worldWidth * 2 ** zoom;

    // A place on the square map of the world, from 0 to 1.
    function onWorld({ latitude, longitude }) {
        const angle = clamp(latitude, -lastLatitude, lastLatitude) * Math.PI / 180;
        return { x: (longitude + 180) / 360, y: (1 - Math.asinh(Math.tan(angle)) / Math.PI) / 2 };
    }

    function onEarth({ x, y }) {
        return { latitude: Math.atan(Math.sinh(Math.PI * (1 - 2 * y))) * 180 / Math.PI, longitude: (x - Math.floor(x)) * 360 - 180 };
    }

    // What a map shows is the place in its middle, on the world, and from how close.
    function onScreen(spot, place, { width, height }) {
        const { x, y } = onWorld(place);
        // The shorter way, which can go over the 180th meridian.
        const east = x - spot.x - Math.round(x - spot.x);
        return { left: width / 2 + east * scaleOf(spot.zoom), top: height / 2 + (y - spot.y) * scaleOf(spot.zoom) };
    }

    function moved(spot, right, down) {
        return { ...spot, x: spot.x - right / scaleOf(spot.zoom), y: clamp(spot.y - down / scaleOf(spot.zoom), 0, 1) };
    }

    function zoomed(spot, levels) {
        return { ...spot, zoom: clamp(spot.zoom + levels, farthest, closest) };
    }

    // Shows all of the span, with nothing of it cut off.
    function spotOf({ latitude, longitude, latitudes, longitudes }, { width, height }) {
        const north = onWorld({ latitude: latitude + latitudes / 2, longitude }).y;
        const south = onWorld({ latitude: latitude - latitudes / 2, longitude }).y;
        const zoom = Math.log2(Math.min(width / (longitudes / 360), height / (south - north)) / worldWidth);
        return { x: onWorld({ latitude, longitude }).x, y: (north + south) / 2, zoom: clamp(zoom, farthest, closest) };
    }

    // As MapSpan reads it (MapText.cs).
    function spanText(spot, { width, height }) {
        const reach = height / 2 / scaleOf(spot.zoom);
        const north = onEarth({ x: spot.x, y: clamp(spot.y - reach, 0, 1) });
        const south = onEarth({ x: spot.x, y: clamp(spot.y + reach, 0, 1) });
        const longitudes = Math.min(360, width / scaleOf(spot.zoom) * 360);
        return [(north.latitude + south.latitude) / 2, north.longitude, north.latitude - south.latitude, longitudes]
            .map((degrees) => String(Math.round(degrees * unitsPerDegree))).join(" ");
    }

    // Whole millionths of a degree (MapText.cs).
    function placeOf(text) {
        const [latitude, longitude] = text.split(" ").map((units) => Number(units) / unitsPerDegree);
        return { latitude, longitude };
    }

    function spanOf(text) {
        const [latitudes, longitudes] = text.split(" ").slice(2).map((units) => Number(units) / unitsPerDegree);
        return { ...placeOf(text), latitudes, longitudes };
    }

    // In pieces, each of which has a place and how far each next one is from the one before it.
    function pathOf(line) {
        const path = [];
        for (let index = 0, piece = line.attribute("Path0"); piece !== null; piece = line.attribute(`Path${++index}`)) {
            const steps = piece.split(" ").map(Number);
            for (let place = 0, latitude = 0, longitude = 0; place + 1 < steps.length; place += 2) {
                latitude += steps[place];
                longitude += steps[place + 1];
                path.push({ latitude: latitude / unitsPerDegree, longitude: longitude / unitsPerDegree });
            }
        }
        return path;
    }

    // What has all of them in it.
    function around(places) {
        const latitudes = places.map(({ latitude }) => latitude);
        let longitudes = places.map(({ longitude }) => longitude);
        if (Math.max(...longitudes) - Math.min(...longitudes) > 180) {
            // It is shorter the other way around, over the 180th meridian.
            longitudes = longitudes.map((longitude) => longitude > 0 ? longitude : longitude + 360);
        }
        const [south, north] = [Math.min(...latitudes), Math.max(...latitudes)];
        const [west, east] = [Math.min(...longitudes), Math.max(...longitudes)];
        const isOnePlace = north - south < smallestSpan / 1000 && east - west < smallestSpan / 1000;
        return {
            latitude: (south + north) / 2,
            longitude: (west + east) / 2,
            latitudes: isOnePlace ? smallestSpan : north - south,
            longitudes: isOnePlace ? smallestSpan : east - west,
        };
    }

    function svgElement(name, attributes) {
        const created = document.createElementNS("http://www.w3.org/2000/svg", name);
        Object.entries(attributes).forEach(([key, value]) => created.setAttribute(key, value));
        return created;
    }

    function createMap(target) {
        const picture = svgElement("svg", {});
        const label = document.createElement("span");
        const pins = new Map();
        label.className = "map-label";
        target.className += " map";
        target.append(picture);

        let view;
        let spot;
        // What it shows: "everything", "region", "user", or "here" after the user has moved it.
        let goal = "everything";
        let region = null;
        let isFollowing = false;
        let zoomAroundUser = followingZoom;
        // What the user moved the map to, and C# hasn't sent back yet.
        let reported = [];
        let chosen;
        let finger = null;
        let reportTimer;

        function readGoal() {
            const wanted = view.attribute("Region");
            const isFollowingNow = view.attribute("IsFollowingUser") === "true";
            const place = reported.indexOf(wanted);
            const isOther = wanted !== region && place < 0;
            if (wanted !== region && place >= 0) {
                reported = reported.slice(place + 1);
            }
            if (isFollowingNow && !isFollowing) {
                goal = "user";
                zoomAroundUser = followingZoom;
            } else if (!isFollowingNow && isOther) {
                goal = wanted === null ? "everything" : "region";
            } else if (!isFollowingNow && isFollowing && goal === "user") {
                goal = "here";
            }
            region = wanted;
            isFollowing = isFollowingNow;
        }

        function room() {
            return {
                width: Math.max(view.width - 2 * margin, 1),
                height: Math.max(view.height - 2 * (view.fillsScreen ? upperMargin : margin), 1),
            };
        }

        function goToGoal(places, hasPins, user) {
            if (goal === "region") {
                spot = spotOf(spanOf(region), room());
            } else if (goal === "user" && user) {
                spot = { ...onWorld(user), zoom: zoomAroundUser };
            } else if (goal === "everything" && places.length > 0) {
                const above = hasPins ? roomForPins : 0;
                const { width, height } = room();
                spot = moved(spotOf(around(places), { width, height: Math.max(height - above, 1) }), 0, above / 2);
            } else if (goal === "everything" && user) {
                spot = spotOf(around([user]), room());
            }
        }

        function report() {
            const text = spanText(spot, room());
            reported = [...reported.slice(-9), text];
            view.send("regionchanged", text);
        }

        function draw() {
            const lines = view.parts.filter(({ name }) => name === "Polyline").map((line) => ({ line, path: pathOf(line) }));
            const pinsNow = view.parts.filter(({ name }) => name === "Pin").map((pin) => ({ pin, place: placeOf(pin.attribute("Location")) }));
            const position = view.attribute("UserLocation");
            const user = view.attribute("IsShowingUser") === "true" && position !== null ? placeOf(position) : null;
            if (!finger) {
                goToGoal([...pinsNow.map(({ place }) => place), ...lines.flatMap(({ path }) => path)], pinsNow.length > 0, user);
            }
            for (const [id, button] of pins) {
                if (!pinsNow.some(({ pin }) => pin.id === id)) {
                    button.remove();
                    pins.delete(id);
                }
            }
            if (!spot) {
                picture.replaceChildren();
                return;
            }

            const drawn = view.isDimmed ? [] : grid();
            for (const { line, path } of lines) {
                drawn.push(svgElement("polyline", {
                    points: path.map((place) => onScreen(spot, place, view)).map(({ left, top }) => `${left.toFixed(1)},${top.toFixed(1)}`).join(" "),
                    fill: "none",
                    stroke: line.color("StrokeColor") ?? "#4285f4",
                    "stroke-width": view.isDimmed ? 1.5 : line.attribute("StrokeWidth") ?? 4,
                    "stroke-linecap": "round",
                    "stroke-linejoin": "round",
                }));
            }
            if (user) {
                const { left, top } = onScreen(spot, user, view);
                drawn.push(svgElement("circle", { class: "map-user", cx: left, cy: top, r: 7 }));
            }
            picture.replaceChildren(...drawn);
            pinsNow.forEach(showPin);
            showLabel(pinsNow.find(({ pin }) => pin.id === chosen));
        }

        // Shows that the map moves and zooms. Its lines stay at the same places.
        function grid() {
            const step = 64 * 2 ** (spot.zoom - Math.floor(spot.zoom));
            const { left, top } = onScreen(spot, { latitude: 0, longitude: 0 }, view);
            const placesOf = (origin, length) => {
                const first = ((origin % step) + step) % step;
                return Array.from({ length: Math.max(Math.ceil((length - first) / step), 0) }, (_, index) => first + index * step);
            };
            return [
                ...placesOf(left, view.width).map((x) => svgElement("line", { class: "map-grid", x1: x, y1: 0, x2: x, y2: view.height })),
                ...placesOf(top, view.height).map((y) => svgElement("line", { class: "map-grid", x1: 0, y1: y, x2: view.width, y2: y })),
            ];
        }

        // The same button for the same pin, so that a click isn't lost while the map moves.
        function showPin({ pin, place }) {
            if (!pins.has(pin.id)) {
                const created = document.createElement("button");
                created.className = "map-pin";
                target.append(created);
                pins.set(pin.id, created);
            }
            const button = pins.get(pin.id);
            const { left, top } = onScreen(spot, place, view);
            button.setAttribute("aria-label", pin.attribute("Label") ?? "");
            button.disabled = !view.isEnabled;
            button.style.color = pin.color("Color") ?? "#ea4335";
            button.style.left = `${left}px`;
            button.style.top = `${top}px`;
            button.onclick = () => {
                chosen = pin.id;
                pin.send("clicked");
                draw();
            };
        }

        function showLabel(shown) {
            const text = shown?.pin.attribute("Label");
            if (!text || view.isDimmed) {
                label.remove();
                return;
            }
            const { left, top } = onScreen(spot, shown.place, view);
            label.textContent = text;
            label.style.left = `${left}px`;
            label.style.top = `${top}px`;
            target.append(label);
        }

        target.onpointerdown = (event) => {
            finger = { x: event.clientX, y: event.clientY, isMoving: false };
        };
        target.onpointermove = (event) => {
            if (!finger || !spot || !view.isEnabled || view.attribute("IsScrollEnabled") === "false") {
                return;
            }
            const [right, down] = [event.clientX - finger.x, event.clientY - finger.y];
            if (!finger.isMoving && Math.hypot(right, down) <= touchSlop) {
                return;
            }
            if (!finger.isMoving) {
                // From now on the mouse can leave the map, and lets go of no pin.
                target.setPointerCapture?.(event.pointerId);
                finger.isMoving = true;
            }
            finger.x = event.clientX;
            finger.y = event.clientY;
            spot = moved(spot, right / view.scale, down / view.scale);
            if (goal === "user") {
                view.send("followingended");
            }
            goal = "here";
            draw();
        };
        target.onpointerup = target.onpointercancel = () => {
            const hasMoved = finger?.isMoving;
            finger = null;
            if (hasMoved) {
                report();
            }
        };
        target.onclick = (event) => {
            if (event.target !== target && event.target?.className === "map-pin") {
                return;
            }
            chosen = undefined;
            label.remove();
        };
        target.onwheel = (event) => {
            if (!spot || !view.isEnabled || view.attribute("IsZoomEnabled") === "false") {
                return;
            }
            event.preventDefault();
            // One notch, whether the browser reports it as about 100 pixels or as 3 lines.
            const notches = event.deltaMode === WheelEvent.DOM_DELTA_PIXEL ? event.deltaY / 100 : event.deltaY / 3;
            spot = zoomed(spot, notches * notchZoom);
            if (goal === "user") {
                zoomAroundUser = spot.zoom;
            } else {
                goal = "here";
            }
            draw();
            clearTimeout(reportTimer);
            reportTimer = setTimeout(report, 300);
        };

        // After each change on the page, once the map has its size.
        return (shown) => {
            view = shown;
            readGoal();
            if (view.width > 0 && view.height > 0) {
                draw();
            }
        };
    }

    return { "Watchious.Map": createMap };
})();
