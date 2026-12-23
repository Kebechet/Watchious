package com.kebechet.watchious.messaging;

import android.content.Context;
import android.net.Uri;
import android.os.SystemClock;
import android.util.Log;

import androidx.annotation.NonNull;
import androidx.annotation.Nullable;

import com.google.android.gms.tasks.Task;
import com.google.android.gms.tasks.Tasks;
import com.google.android.gms.wearable.CapabilityClient;
import com.google.android.gms.wearable.DataClient;
import com.google.android.gms.wearable.DataEvent;
import com.google.android.gms.wearable.DataEventBuffer;
import com.google.android.gms.wearable.DataItem;
import com.google.android.gms.wearable.DataMap;
import com.google.android.gms.wearable.DataMapItem;
import com.google.android.gms.wearable.MessageClient;
import com.google.android.gms.wearable.MessageEvent;
import com.google.android.gms.wearable.Node;
import com.google.android.gms.wearable.PutDataMapRequest;
import com.google.android.gms.wearable.PutDataRequest;
import com.google.android.gms.wearable.Wearable;

import java.util.ArrayList;
import java.util.Comparator;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;

// The Wearable Data Layer for Watchious.Messaging, which .NET binds. Only platform and Java types appear in its
// public API: the Play Services listener interfaces are implemented by private fields, because the .NET binding
// generator drops a public class that implements types it can't see.
public final class WatchiousDataLayer {
    // Everything comes twice while the app runs: from the listeners here, and from WatchiousMessagingService, which starts
    // a closed app. The id or uri is the same both times. onHandled, if any, runs once the app is done.
    public interface Listener {
        void onMessage(@NonNull String id, @NonNull String path, @NonNull byte[] data, @Nullable Runnable onHandled);

        void onDataItem(@NonNull String uri, @NonNull String path, @NonNull Map<String, String> values, @Nullable Runnable onHandled);

        void onReachabilityChanged(boolean isReachable);
    }

    public interface Callback {
        // error is null on success.
        void onComplete(@Nullable String error);
    }

    public interface ResultCallback {
        void onResult(boolean result);
    }

    static final String LOG_TAG = "Watchious";
    // Not the plugin's wearable_app, which the watch app has: a second watch of the same phone would count as a phone.
    private static final String PHONE_APP_CAPABILITY = "watchious_phone_app";
    private static final String USER_INFO_PATH = "/userinfo/";
    private static final long USER_INFO_LIFETIME_MILLIS = TimeUnit.DAYS.toMillis(30);

    private static final Object CURRENT_LOCK = new Object();
    @Nullable
    private static WatchiousDataLayer current;

    private final Context context;
    private final Listener listener;
    private final MessageClient.OnMessageReceivedListener messageListener;
    private final DataClient.OnDataChangedListener dataListener;
    private final CapabilityClient.OnCapabilityChangedListener capabilityListener;
    @Nullable
    private volatile String localNodeId;

    public WatchiousDataLayer(@NonNull Context context, @NonNull Listener listener) {
        this.context = context.getApplicationContext();
        this.listener = listener;
        this.messageListener = messageEvent -> deliver(messageEvent, null);
        this.dataListener = dataEvents -> {
            try {
                deliver(changedItems(dataEvents), null);
            } finally {
                dataEvents.release();
            }
        };
        this.capabilityListener = capability -> isPhoneReachable(listener::onReachabilityChanged);
    }

    // For WatchiousMessagingService, which may be what started the process. Null when the app hasn't started by then.
    @Nullable
    static WatchiousDataLayer waitForStart(long timeoutMillis) throws InterruptedException {
        long end = SystemClock.elapsedRealtime() + timeoutMillis;
        synchronized (CURRENT_LOCK) {
            while (current == null) {
                long left = end - SystemClock.elapsedRealtime();
                if (left <= 0) {
                    return null;
                }
                CURRENT_LOCK.wait(left);
            }
            return current;
        }
    }

    public void start() {
        Wearable.getMessageClient(context).addListener(messageListener);
        Wearable.getDataClient(context).addListener(dataListener);
        Wearable.getCapabilityClient(context).addListener(capabilityListener, PHONE_APP_CAPABILITY);
        // Then the data items set while the app wasn't running, such as the phone's latest application context, once
        // this watch's own node id is known to tell them apart.
        Wearable.getNodeClient(context).getLocalNode().addOnCompleteListener(nodeTask -> {
            localNodeId = nodeTask.isSuccessful() && nodeTask.getResult() != null ? nodeTask.getResult().getId() : "";
            synchronized (CURRENT_LOCK) {
                current = this;
                CURRENT_LOCK.notifyAll();
            }
            Wearable.getDataClient(context).getDataItems().addOnSuccessListener(items -> {
                try {
                    List<DataItem> all = new ArrayList<>();
                    items.forEach(all::add);
                    deliver(all, null);
                    deleteOldUserInfos(all);
                } finally {
                    items.release();
                }
            });
        });
    }

    public void stop() {
        synchronized (CURRENT_LOCK) {
            if (current == this) {
                current = null;
            }
        }
        Wearable.getMessageClient(context).removeListener(messageListener);
        Wearable.getDataClient(context).removeListener(dataListener);
        Wearable.getCapabilityClient(context).removeListener(capabilityListener, PHONE_APP_CAPABILITY);
    }

    public void isPhoneReachable(@NonNull ResultCallback callback) {
        Wearable.getNodeClient(context).getConnectedNodes().addOnCompleteListener(task ->
            callback.onResult(task.isSuccessful() && task.getResult() != null && !task.getResult().isEmpty()));
    }

    public void isPhoneAppInstalled(@NonNull ResultCallback callback) {
        Wearable.getCapabilityClient(context).getCapability(PHONE_APP_CAPABILITY, CapabilityClient.FILTER_ALL).addOnCompleteListener(task ->
            callback.onResult(task.isSuccessful() && task.getResult() != null && !task.getResult().getNodes().isEmpty()));
    }

    // Sends to every connected node; a watch is normally connected to one phone.
    public void sendMessage(@NonNull String path, @NonNull byte[] data, @NonNull Callback callback) {
        MessageClient messageClient = Wearable.getMessageClient(context);
        Wearable.getNodeClient(context).getConnectedNodes().addOnCompleteListener(nodesTask -> {
            if (!nodesTask.isSuccessful() || nodesTask.getResult() == null) {
                callback.onComplete(describe(nodesTask.getException(), "The connected phone couldn't be found."));
                return;
            }

            List<Node> nodes = nodesTask.getResult();
            if (nodes.isEmpty()) {
                callback.onComplete("No phone is connected.");
                return;
            }

            List<Task<Integer>> sends = new ArrayList<>();
            for (Node node : nodes) {
                sends.add(messageClient.sendMessage(node.getId(), path, data));
            }
            Tasks.whenAll(sends).addOnCompleteListener(sendTask ->
                callback.onComplete(sendTask.isSuccessful() ? null : describe(sendTask.getException(), "The message wasn't sent.")));
        });
    }

    public void putDataItem(@NonNull String path, @NonNull Map<String, String> values, @NonNull Callback callback) {
        PutDataMapRequest request = PutDataMapRequest.create(path);
        DataMap dataMap = request.getDataMap();
        for (Map.Entry<String, String> value : values.entrySet()) {
            dataMap.putString(value.getKey(), value.getValue());
        }
        PutDataRequest putRequest = request.asPutDataRequest().setUrgent();
        Wearable.getDataClient(context).putDataItem(putRequest).addOnCompleteListener(task ->
            callback.onComplete(task.isSuccessful() ? null : describe(task.getException(), "The data item wasn't saved.")));
    }

    public void deleteDataItem(@NonNull String uri, @NonNull Callback callback) {
        Wearable.getDataClient(context).deleteDataItems(Uri.parse(uri)).addOnCompleteListener(task ->
            callback.onComplete(task.isSuccessful() ? null : describe(task.getException(), "The data item wasn't deleted.")));
    }

    @NonNull
    static List<DataItem> changedItems(@NonNull DataEventBuffer dataEvents) {
        List<DataItem> items = new ArrayList<>();
        for (DataEvent dataEvent : dataEvents) {
            if (dataEvent.getType() == DataEvent.TYPE_CHANGED) {
                items.add(dataEvent.getDataItem());
            }
        }
        return items;
    }

    void deliver(@NonNull MessageEvent messageEvent, @Nullable CountDownLatch handled) {
        String id = messageEvent.getSourceNodeId() + "/" + messageEvent.getRequestId();
        listener.onMessage(id, messageEvent.getPath(), messageEvent.getData(), handled == null ? null : handled::countDown);
    }

    // In the order the phone put them, which the Data Layer doesn't keep. Counts handled down for each item.
    void deliver(@NonNull List<DataItem> items, @Nullable CountDownLatch handled) {
        items.sort(Comparator.comparingLong(WatchiousDataLayer::timestamp));
        for (DataItem item : items) {
            Runnable onHandled = handled == null ? null : handled::countDown;
            if (isOwn(item)) {
                if (onHandled != null) {
                    onHandled.run();
                }
                continue;
            }

            Map<String, String> values = new HashMap<>();
            DataMap dataMap = DataMapItem.fromDataItem(item).getDataMap();
            for (String key : dataMap.keySet()) {
                Object value = dataMap.get(key);
                if (value != null) {
                    values.put(key, value.toString());
                }
            }
            String path = item.getUri().getPath();
            listener.onDataItem(item.getUri().toString(), path == null ? "" : path, values, onHandled);
        }
    }

    // The Data Layer reports this watch's own changes too, under its node id. Before that id is known nothing is
    // delivered; start() delivers the items once it is.
    private boolean isOwn(@NonNull DataItem item) {
        String local = localNodeId;
        return local == null || local.equals(item.getUri().getHost());
    }

    // The plugin on the phone doesn't delete the ones it got, so they would pile up.
    private void deleteOldUserInfos(@NonNull List<DataItem> items) {
        long oldest = System.currentTimeMillis() - USER_INFO_LIFETIME_MILLIS;
        for (DataItem item : items) {
            String path = item.getUri().getPath();
            if (isOwn(item) && path != null && path.startsWith(USER_INFO_PATH) && timestamp(item) < oldest) {
                Wearable.getDataClient(context).deleteDataItems(item.getUri());
            }
        }
    }

    // The plugin's is a long, this package's a string. 0 without one.
    private static long timestamp(@NonNull DataItem item) {
        Object value = DataMapItem.fromDataItem(item).getDataMap().get("timestamp");
        try {
            return value == null ? 0 : Long.parseLong(value.toString());
        } catch (NumberFormatException exception) {
            Log.w(LOG_TAG, "The data item " + item.getUri() + " has the timestamp " + value + ".");
            return 0;
        }
    }

    @NonNull
    private static String describe(@Nullable Exception exception, @NonNull String fallback) {
        return exception == null || exception.getMessage() == null ? fallback : exception.getMessage();
    }
}
