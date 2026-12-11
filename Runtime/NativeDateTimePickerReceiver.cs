using UnityEngine;

namespace NativePickers
{
    /// <summary>Target of UnitySendMessage from the Android / iOS / WebGL native layers.</summary>
    public sealed class NativeDateTimePickerReceiver : MonoBehaviour
    {
        public void OnNativeResult(string payload) { NativeDateTimePicker.Handle(payload); }
        void Update() { NativeDateTimePicker.Poll(); }
    }
}
