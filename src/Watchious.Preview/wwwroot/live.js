"use strict";

// Live mode's page, beside the watch on which the live host draws the app (LivePages.cs).
const simulation = window.watchiousSimulation;
const socketUrl = new URL("live/page", location.href);
socketUrl.protocol = location.protocol === "https:" ? "wss:" : "ws:";
const socket = new WebSocket(socketUrl);
simulation.connect((message) => {
    if (socket.readyState === WebSocket.OPEN) {
        socket.send(JSON.stringify(message));
    }
});
socket.onmessage = (event) => {
    const message = JSON.parse(event.data);
    if (!simulation.receive(message) && message.watches !== undefined) {
        simulation.showTold(message.told);
        const status = document.getElementById("status");
        status.textContent = message.watches === 0 ? "waiting for a watch" : message.watches === 1 ? "one watch" : `${message.watches} watches`;
    }
};
socket.onclose = () => {
    const error = document.getElementById("error");
    error.textContent = "The app stopped. This page shows it again once it runs.";
    error.hidden = false;
    window.watchiousRunningCode.reloadAfterChange();
};
