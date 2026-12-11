mergeInto(LibraryManager.library, {

  // Returns 1 if the browser picker was opened, 0 if C# should use the uGUI picker instead.
  NDTP_WebShow: function (csvPtr) {
    try {
      var a = UTF8ToString(csvPtr).split('|');
      var id = a[0], isTime = a[1] === '1';
      var pad = function (n, l) { n = '' + n; while (n.length < l) n = '0' + n; return n; };
      var ymd = function (y, m, d) { return pad(y, 4) + '-' + pad(m, 2) + '-' + pad(d, 2); };

      var old = document.getElementById('ndtp-input');
      if (old) old.remove();

      var inp = document.createElement('input');
      inp.id = 'ndtp-input';
      inp.type = isTime ? 'time' : 'date';
      inp.style.cssText = 'position:fixed;left:50%;top:50%;width:1px;height:1px;opacity:0;border:0;padding:0;';
      inp.value = isTime ? pad(a[5], 2) + ':' + pad(a[6], 2) : ymd(a[2], a[3], a[4]);
      if (a[8] === '1')  inp.min = isTime ? pad(a[16] || 0, 2) + ':' + pad(a[17] || 0, 2) : ymd(a[9], a[10], a[11]);
      if (a[12] === '1') inp.max = ymd(a[13], a[14], a[15]);

      var finished = false;
      var finish = function (payload) {
        if (finished) return;
        finished = true;
        SendMessage('NativeDateTimePicker', 'OnNativeResult', payload);
        setTimeout(function () { inp.remove(); }, 0);
      };

      inp.addEventListener('change', function () {
        if (!inp.value) { finish(id + '|cancel'); return; }
        var v = inp.value.split(isTime ? ':' : '-');
        finish(isTime
          ? id + '|ok|' + a[2] + '|' + a[3] + '|' + a[4] + '|' + parseInt(v[0], 10) + '|' + parseInt(v[1], 10)
          : id + '|ok|' + parseInt(v[0], 10) + '|' + parseInt(v[1], 10) + '|' + parseInt(v[2], 10) + '|0|0');
      });
      inp.addEventListener('cancel', function () { finish(id + '|cancel'); });

      document.body.appendChild(inp);
      if (typeof inp.showPicker !== 'function') { inp.remove(); return 0; }
      inp.showPicker();          // throws NotAllowedError without a recent user gesture
      return 1;
    } catch (e) {
      return 0;
    }
  },

  // Browser time-zone offset (minutes, JS sign convention) for the given wall-clock time.
  NDTP_WebTzOffset: function (y, m, d, h, mi) {
    return new Date(y, m - 1, d, h, mi).getTimezoneOffset();
  }
});
