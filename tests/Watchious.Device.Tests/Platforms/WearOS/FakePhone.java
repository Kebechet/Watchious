package com.kebechet.watchious.messaging;

import android.net.Uri;

import com.google.android.gms.wearable.DataItem;
import com.google.android.gms.wearable.DataItemAsset;
import com.google.android.gms.wearable.MessageEvent;
import com.google.android.gms.wearable.PutDataMapRequest;

import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Map;

// Gives WatchiousDataLayer what the Data Layer would get from a phone. In its package, as only that may call deliver.
public final class FakePhone {
    private static final long START_TIMEOUT_MILLIS = 10_000;

    private static int lastRequestId;

    private FakePhone() {
    }

    public static void sendMessage(String json) throws InterruptedException {
        byte[] data = json.getBytes(StandardCharsets.UTF_8);
        int requestId = ++lastRequestId;
        WatchiousDataLayer.waitForStart(START_TIMEOUT_MILLIS).deliver(new MessageEvent() {
            @Override
            public byte[] getData() {
                return data;
            }

            @Override
            public String getPath() {
                return "/message";
            }

            @Override
            public String getSourceNodeId() {
                return "phone";
            }

            @Override
            public int getRequestId() {
                return requestId;
            }
        }, null);
    }

    public static void putDataItem(String path, String key, String json) throws InterruptedException {
        PutDataMapRequest request = PutDataMapRequest.create(path);
        request.getDataMap().putString(key, json);
        request.getDataMap().putLong("timestamp", System.currentTimeMillis());
        byte[] data = request.getDataMap().toByteArray();
        Uri uri = Uri.parse("wear://phone" + path);
        List<DataItem> items = new ArrayList<>();
        items.add(new DataItem() {
            @Override
            public Uri getUri() {
                return uri;
            }

            @Override
            public byte[] getData() {
                return data;
            }

            @Override
            public DataItem setData(byte[] newData) {
                throw new UnsupportedOperationException();
            }

            @Override
            public Map<String, DataItemAsset> getAssets() {
                return Collections.emptyMap();
            }

            @Override
            public DataItem freeze() {
                return this;
            }

            @Override
            public boolean isDataValid() {
                return true;
            }
        });
        WatchiousDataLayer.waitForStart(START_TIMEOUT_MILLIS).deliver(items, null);
    }
}
