package com.abhiwan.ndtp;

import android.content.DialogInterface;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.text.format.DateFormat;
import android.view.View;
import android.widget.Toast;

import androidx.appcompat.app.AppCompatActivity;

import com.google.android.material.datepicker.CalendarConstraints;
import com.google.android.material.datepicker.CompositeDateValidator;
import com.google.android.material.datepicker.DateValidatorPointBackward;
import com.google.android.material.datepicker.DateValidatorPointForward;
import com.google.android.material.datepicker.MaterialDatePicker;
import com.google.android.material.datepicker.MaterialPickerOnPositiveButtonClickListener;
import com.google.android.material.timepicker.MaterialTimePicker;
import com.google.android.material.timepicker.TimeFormat;

import java.util.ArrayList;
import java.util.Calendar;
import java.util.Locale;
import java.util.TimeZone;

/** Transparent FragmentActivity that hosts the Material pickers (UnityPlayerActivity is not a FragmentActivity). */
public class PickerActivity extends AppCompatActivity {
    public static final String EXTRA = "ndtp.csv";
    private boolean delivered;
    private int gen = 0;   // identifies the picker that is currently showing
    private String id = "0";

    @Override
    protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        String csv = getIntent().getStringExtra(EXTRA);
        if (saved != null || csv == null) { finish(); return; }

        String[] a = csv.split("\\|");
        id = a[0];
        boolean isTime = a[1].equals("1");
        int y = n(a, 2), m = n(a, 3), d = n(a, 4), h = n(a, 5), mi = n(a, 6), is24 = n(a, 7);
        boolean hasMin = n(a, 8) == 1, hasMax = n(a, 12) == 1;
        long minMs = hasMin ? utcMs(n(a, 9), n(a, 10), n(a, 11)) : 0;
        long maxMs = hasMax ? utcMs(n(a, 13), n(a, 14), n(a, 15)) : 0;

        int minH = a.length > 17 ? n(a, 16) : 0, minMi = a.length > 17 ? n(a, 17) : 0;
        if (isTime) showTime(h, mi, is24, hasMin, minH, minMi);
        else showDate(utcMs(y, m, d), hasMin, minMs, hasMax, maxMs);
    }

    private void showDate(long sel, boolean hasMin, long minMs, boolean hasMax, long maxMs) {
        CalendarConstraints.Builder cb = new CalendarConstraints.Builder();
        ArrayList<CalendarConstraints.DateValidator> vs = new ArrayList<CalendarConstraints.DateValidator>();
        if (hasMin) { if (sel < minMs) sel = minMs; cb.setStart(minMs); vs.add(DateValidatorPointForward.from(minMs)); }
        if (hasMax) { if (sel > maxMs) sel = maxMs; cb.setEnd(maxMs); vs.add(DateValidatorPointBackward.before(maxMs)); }
        if (vs.size() == 1) cb.setValidator(vs.get(0));
        else if (vs.size() > 1) cb.setValidator(CompositeDateValidator.allOf(vs));
        cb.setOpenAt(sel);

        final MaterialDatePicker<Long> p = MaterialDatePicker.Builder.datePicker()
                .setSelection(sel)
                .setCalendarConstraints(cb.build())
                .setInputMode(MaterialDatePicker.INPUT_MODE_CALENDAR)
                .build();
        p.addOnPositiveButtonClickListener(new MaterialPickerOnPositiveButtonClickListener<Long>() {
            @Override public void onPositiveButtonClick(Long s) {
                Calendar c = Calendar.getInstance(TimeZone.getTimeZone("UTC"));
                c.setTimeInMillis(s);
                deliver("ok|" + c.get(Calendar.YEAR) + "|" + (c.get(Calendar.MONTH) + 1) + "|"
                        + c.get(Calendar.DAY_OF_MONTH) + "|0|0");
            }
        });
        p.addOnDismissListener(dismiss(++gen));
        p.show(getSupportFragmentManager(), "ndtp");
    }

    private void showTime(final int h, final int mi, final int is24Arg, final boolean hasMin, final int minH, final int minMi) {
        boolean is24 = is24Arg == 1 || (is24Arg == -1 && DateFormat.is24HourFormat(this));
        final int myGen = ++gen;
        final MaterialTimePicker t = new MaterialTimePicker.Builder()
                .setTimeFormat(is24 ? TimeFormat.CLOCK_24H : TimeFormat.CLOCK_12H)
                .setHour(h).setMinute(mi)
                .setInputMode(MaterialTimePicker.INPUT_MODE_CLOCK)
                .build();
        t.addOnPositiveButtonClickListener(new View.OnClickListener() {
            @Override public void onClick(View v) {
                int hh = t.getHour(), mm = t.getMinute();
                if (hasMin && hh * 60 + mm < minH * 60 + minMi) {
                    // MaterialTimePicker has no minimum: tell the user and reopen at the earliest allowed time.
                    Toast.makeText(PickerActivity.this,
                            String.format(Locale.getDefault(), "Pick %02d:%02d or later", minH, minMi),
                            Toast.LENGTH_SHORT).show();
                    gen++;   // the dismiss of this picker must not count as a cancel
                    new Handler(Looper.getMainLooper()).post(new Runnable() {
                        @Override public void run() { showTime(minH, minMi, is24Arg, hasMin, minH, minMi); }
                    });
                    return;
                }
                deliver("ok|0|0|0|" + hh + "|" + mm);
            }
        });
        t.addOnDismissListener(dismiss(myGen));
        t.show(getSupportFragmentManager(), "ndtp" + myGen);
    }

    private DialogInterface.OnDismissListener dismiss(final int forGen) {
        return new DialogInterface.OnDismissListener() {
            @Override public void onDismiss(DialogInterface d) {
                if (forGen != gen) return;   // replaced by a newer picker
                deliver("cancel");           // no-op if OK already delivered
                finish();
                overridePendingTransition(0, 0);
            }
        };
    }

    private void deliver(String rest) {
        if (delivered) return;
        delivered = true;
        PickerBridge.send(id + "|" + rest);
    }

    private static long utcMs(int y, int m, int d) {
        Calendar c = Calendar.getInstance(TimeZone.getTimeZone("UTC"));
        c.clear();
        c.set(y, m - 1, d);
        return c.getTimeInMillis();
    }

    private static int n(String[] a, int i) { return Integer.parseInt(a[i]); }
}
