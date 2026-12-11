using System;
using UnityEngine;
using NativePickers;

/// <summary>Drop on any GameObject. Uses IMGUI so no Canvas is needed.</summary>
public class NativeDateTimePickerDemo : MonoBehaviour
{
    string _log = "Tap a button";

    void Show(PickResult r, string label)
    {
        _log = r.Confirmed ? label + ": " + r.Value.ToString("yyyy-MM-dd HH:mm") + " (" + r.Value.Kind + ")"
                           : (r.Error ?? "Cancelled");
    }

    void OnGUI()
    {
        float s = Mathf.Max(1f, Screen.dpi / 120f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        GUILayout.BeginArea(new Rect(20, 20, Screen.width / s - 40, Screen.height / s - 40));
        if (GUILayout.Button("Pick date (local)", GUILayout.Height(50)))
            NativeDateTimePicker.PickDate(r => Show(r, "Date"));
        if (GUILayout.Button("Pick time (UTC)", GUILayout.Height(50)))
            NativeDateTimePicker.PickTime(r => Show(r, "Time"), output: TimeBase.Utc);
        if (GUILayout.Button("Pick date + time (as picked, min = today)", GUILayout.Height(50)))
            NativeDateTimePicker.PickDateTime(r => Show(r, "DateTime"), min: DateTime.Today, output: TimeBase.AsPicked);
        if (GUILayout.Button("Date + time, no past (disablePast)", GUILayout.Height(50)))
            NativeDateTimePicker.PickDateTime(r => Show(r, "Future"), disablePast: true);
        GUILayout.Label(_log);
        GUILayout.EndArea();
    }
}
