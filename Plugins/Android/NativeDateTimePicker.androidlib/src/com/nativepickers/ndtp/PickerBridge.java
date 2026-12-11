package com.nativepickers.ndtp;

import android.app.Activity;
import android.content.Intent;

public final class PickerBridge {
    private PickerBridge() {}

    public static void show(final Activity activity, final String csv) {
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                Intent i = new Intent(activity, PickerActivity.class);
                i.putExtra(PickerActivity.EXTRA, csv);
                i.addFlags(Intent.FLAG_ACTIVITY_NO_ANIMATION);
                activity.startActivity(i);
            }
        });
    }

    /** Reflection keeps this library free of a compile-time dependency on Unity's classes.jar. */
    static void send(String payload) {
        try {
            Class<?> c = Class.forName("com.unity3d.player.UnityPlayer");
            c.getMethod("UnitySendMessage", String.class, String.class, String.class)
                    .invoke(null, "NativeDateTimePicker", "OnNativeResult", payload);
        } catch (Throwable t) {
            android.util.Log.e("NDTP", "UnitySendMessage failed", t);
        }
    }
}
