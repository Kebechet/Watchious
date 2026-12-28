"use strict";

// What stands beside the watch, on the preview's and on live mode's page: the controls of simulation.html, each for one of
// PreviewSettings.cs, the app's notifications, the phone, and what the watch shows of the app outside of it (glance.js).
window.watchiousSimulation = (() => {
    const controls = [...document.querySelectorAll("[data-setting]")];
    const names = [...new Set(controls.map((control) => control.dataset.setting))];
    const listeners = [];
    // The values that these controls had before live mode's watch told its own.
    const untold = new Map();
    let send = () => {};

    for (const control of controls) {
        control.addEventListener("change", () => changed(control.dataset.setting));
    }
    const sliders = controls.filter((control) => control.type === "range");
    sliders.forEach((slider) => slider.addEventListener("input", showNumbers));
    // The watch's extra buttons: on the preview's watch, or on live mode's page.
    const hardwareButtons = ["Stem1", "Stem2", "Stem3"].map((name) => {
        const button = part("button", name.toLowerCase(), name);
        button.title = `Press ${name} (IHardwareButtons)`;
        button.onclick = () => send({ button: name });
        return button;
    });
    document.getElementById("hardware-buttons").append(...hardwareButtons);
    showNumbers();

    function showNumbers() {
        sliders.forEach((slider) => {
            const isZero = slider.value === "0" && slider.dataset.zero;
            slider.nextElementSibling.textContent = isZero ? slider.dataset.zero : `${slider.value} ${slider.dataset.unit}`;
        });
        hardwareButtons.forEach((button, index) => (button.hidden = index >= Number(get("buttons"))));
    }

    function controlsOf(name) {
        return controls.filter((control) => control.dataset.setting === name);
    }

    // As text. Several checkboxes with one name are a list: "ReduceMotion,HighContrast".
    function get(name) {
        const [control, ...others] = controlsOf(name);
        if (others.length > 0) {
            return controlsOf(name).filter((box) => box.checked).map((box) => box.value).join(",");
        }
        return control.type === "checkbox" ? String(control.checked) : control.value;
    }

    function show(name, value) {
        const [control, ...others] = controlsOf(name);
        if (others.length > 0) {
            const chosen = value.split(",");
            controlsOf(name).forEach((box) => (box.checked = chosen.includes(box.value)));
        } else if (control.type === "checkbox") {
            control.checked = value === "true";
        } else {
            control.value = value;
        }
        showNumbers();
    }

    function changed(name) {
        showNumbers();
        listeners.forEach((listener) => listener(name, get(name)));
        send({ settings: { [name]: get(name) } });
    }

    // What the watch says of itself, which nobody can change here.
    function showTold(told) {
        for (const name of names) {
            const isTold = name in told;
            if (isTold && !untold.has(name)) {
                untold.set(name, get(name));
            }
            if (isTold || untold.has(name)) {
                show(name, isTold ? told[name] : untold.get(name));
            }
            if (!isTold) {
                untold.delete(name);
            }
            controlsOf(name).forEach((control) => (control.disabled = isTold));
        }
    }

    function set(name, value) {
        if (!untold.has(name) && get(name) !== value) {
            show(name, value);
            changed(name);
        }
    }

    // The app's notifications, the newest first. A new one with the id of another replaces it.
    const list = document.getElementById("notifications");
    const cards = new Map();
    // What the app draws in some of them itself on an Apple Watch, which comes after its notification.
    let views = new Map();

    function part(tag, className, text) {
        const created = document.createElement(tag);
        created.className = className;
        created.textContent = text;
        return created;
    }

    function removeNotification(id) {
        cards.get(id)?.remove();
        cards.delete(id);
    }

    function answer(notification, action, text) {
        // The user is in the app then.
        if (!action || action.opensApp) {
            set("ambient", "false");
            set("app", "Active");
        }
        send({ notification: { id: notification.id, action: action?.id ?? null, text: text ?? null } });
        removeNotification(notification.id);
    }

    function contentOf(notification) {
        const view = views.get(notification.id);
        const content = part(view ? "div" : "button", "notification-content", "");
        // On the watch a tap beside the controls of an interactive view does nothing.
        if (!view?.isInteractive) {
            content.title = "Tap the notification";
            content.onclick = () => answer(notification);
        }
        if (view) {
            content.classList.add("own");
            content.classList.toggle("interactive", view.isInteractive);
            content.append(view.element);
            return content;
        }
        content.append(part("strong", "", notification.title));
        for (const text of [notification.subtitle, notification.body].filter(Boolean)) {
            content.append(part("span", "", text));
        }
        if (notification.image) {
            const image = document.createElement("img");
            image.alt = "";
            image.src = notification.image;
            image.onerror = () => image.remove();
            content.append(image);
        }
        return content;
    }

    function showNotificationViews(shown) {
        const isSame = shown.length === views.size && shown.every(({ id, element }) => views.get(id)?.element === element);
        if (isSame) {
            return;
        }
        views = new Map(shown.map((view) => [view.id, view]));
        for (const card of cards.values()) {
            card.showContent();
        }
    }

    function showNotification(notification) {
        removeNotification(notification.id);
        const card = part("article", "notification", "");
        const content = part("div", "", "");
        card.showContent = () => content.replaceChildren(contentOf(notification));
        card.showContent();
        const dismiss = part("button", "notification-dismiss", "✕");
        dismiss.title = "Dismiss the notification";
        dismiss.onclick = () => {
            send({ notification: { id: notification.id, isDismissed: true } });
            removeNotification(notification.id);
        };
        card.append(content, dismiss, ...notification.actions.map((action) => actionView(notification, action)));
        cards.set(notification.id, card);
        list.prepend(card);
    }

    function actionView(notification, action) {
        if (action.placeholder === null) {
            const button = part("button", action.isDestructive ? "notification-action destructive" : "notification-action", action.title);
            button.onclick = () => answer(notification, action);
            return button;
        }
        const form = part("form", "notification-reply", "");
        const input = document.createElement("input");
        input.placeholder = action.placeholder || action.title;
        input.setAttribute("aria-label", action.title);
        form.onsubmit = (event) => {
            event.preventDefault();
            answer(notification, action, input.value);
        };
        form.append(input, part("button", "notification-action", action.title), ...action.replies.map((reply) => {
            const button = part("button", "notification-action", reply);
            button.type = "button";
            button.onclick = () => answer(notification, action, reply);
            return button;
        }));
        return form;
    }

    // The phone, which sends and shows what it and the watch app sent.
    const phoneLog = document.getElementById("phone-log");
    const longestPhoneLog = 20;
    const deliveryNames = { applicationContext: "context", userInfo: "user info" };

    document.getElementById("phone-form").onsubmit = (event) => {
        event.preventDefault();
        const [kind, values] = ["phone-kind", "phone-values"].map((id) => document.getElementById(id).value);
        send({ phone: { kind, values } });
    };

    // The app comes to the front, as after a tap on a complication or a card.
    function openApp(route) {
        set("ambient", "false");
        set("app", "Active");
        if (route !== null) {
            send({ route });
        }
    }

    window.watchiousGlance.onTap(openApp);

    // The app's intents, and what Siri says after the last one.
    const intentAnswer = document.getElementById("app-intent-answer");

    // "start_run" is "Start run".
    function nameOf(id) {
        const name = id.replaceAll("_", " ");
        return name[0].toUpperCase() + name.slice(1);
    }

    function showIntents(ids) {
        const buttons = ids.map((id) => {
            const button = part("button", "", nameOf(id));
            button.onclick = () => {
                intentAnswer.textContent = "";
                send({ appIntent: id });
            };
            return button;
        });
        document.getElementById("app-intent-buttons").replaceChildren(...buttons);
        intentAnswer.textContent = "";
        document.getElementById("app-intents").hidden = false;
    }

    function showIntentAnswer({ dialog, route, error }) {
        intentAnswer.textContent = error ?? dialog ?? "Done, without a word.";
        intentAnswer.classList.toggle("error", error !== null);
        if (route !== null) {
            openApp(route);
        }
    }

    // As in the Control Center: a tap shows the new state at once, and the app then says what it is.
    const toggles = new Map();

    function showToggle({ id, data }) {
        if (!toggles.has(id)) {
            const label = part("label", "", "");
            const input = document.createElement("input");
            input.type = "checkbox";
            input.onchange = () => send({ toggle: { id, isOn: input.checked } });
            label.append(input, ` ${nameOf(id)}`);
            toggles.set(id, input);
            const section = document.getElementById("toggles");
            section.append(label);
            section.hidden = false;
        }
        toggles.get(id).checked = JSON.parse(data).isOn;
    }

    function showDelivery({ kind, values, isFromWatch, note }) {
        const entry = part("li", isFromWatch ? "from-watch" : "from-phone", "");
        entry.append(part("strong", "", `${isFromWatch ? "Watch" : "Phone"}: ${deliveryNames[kind] ?? kind}`), part("code", "", values));
        if (note) {
            entry.append(part("em", "", note));
        }
        phoneLog.prepend(entry);
        phoneLog.children[longestPhoneLog]?.remove();
    }

    return {
        names,
        get,
        set,
        show,
        showNotificationViews,
        showTold,
        onChange: (listener) => listeners.push(listener),
        connect: (sender) => (send = sender),
        // Whether the message was for these.
        receive(message) {
            if (message.settings) {
                for (const [name, value] of Object.entries(message.settings).filter(([name]) => names.includes(name))) {
                    if (untold.has(name)) {
                        untold.set(name, value);
                    } else {
                        show(name, value);
                    }
                }
            } else if (message.notification) {
                showNotification(message.notification);
            } else if (message.goneNotification !== undefined) {
                removeNotification(message.goneNotification);
            } else if (message.phone) {
                showDelivery(message.phone);
            } else if (message.complication) {
                window.watchiousGlance.showComplication(message.complication);
            } else if (message.card) {
                window.watchiousGlance.showCard(message.card);
            } else if (message.appIntents) {
                showIntents(message.appIntents);
            } else if (message.appIntentAnswer) {
                showIntentAnswer(message.appIntentAnswer);
            } else if (message.toggle) {
                showToggle(message.toggle);
            } else {
                return false;
            }
            return true;
        },
    };
})();
