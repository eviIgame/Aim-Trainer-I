// Plays a synthesized "Jingle Bells" with the browser's Web Audio API, optionally looping as background music.
// Called from C# (see JingleBells.cs). No audio files: every note is a few oscillators with a bell-like envelope,
// plus a soft sleigh-bell tick on each beat.
mergeInto(LibraryManager.library, {

  // Starts the tune. bpm = tempo, volume = 0..1, loop = 1 to repeat forever.
  // Returns the length of one pass in seconds (0 if Web Audio is unavailable).
  JingleBells_Play: function (bpm, volume, loop) {
    var Ctx = window.AudioContext || window.webkitAudioContext;
    if (!Ctx) return 0;

    var s = window.__jingleBells || (window.__jingleBells = { ctx: null, master: null, voices: [], endAt: 0, timer: 0, volume: 1 });
    if (!s.ctx) s.ctx = new Ctx();
    var ctx = s.ctx;
    if (ctx.state === 'suspended') ctx.resume();   // browsers only allow sound after a click or key press

    // Cut off whatever is still playing from an earlier call.
    if (s.timer) { clearInterval(s.timer); s.timer = 0; }
    if (s.master) {
      s.master.gain.cancelScheduledValues(ctx.currentTime);
      s.master.gain.setTargetAtTime(0, ctx.currentTime, 0.03);
      for (var i = 0; i < s.voices.length; i++) { try { s.voices[i].stop(ctx.currentTime + 0.2); } catch (e) {} }
    }
    s.voices = [];
    s.volume = Math.max(0, Math.min(1, volume));
    s.master = ctx.createGain();
    s.master.gain.setValueAtTime(0, ctx.currentTime);
    s.master.gain.linearRampToValueAtTime(s.volume * 0.35, ctx.currentTime + 1.2);   // gentle fade-in
    s.master.connect(ctx.destination);

    // [MIDI note, length in beats]. Key of C, 4/4: verse, chorus, repeat, ending.
    var A = [[76,1],[76,1],[76,2],[76,1],[76,1],[76,2],[76,1],[79,1],[72,1.5],[74,0.5],[76,4]];
    var B = [[77,1],[77,1],[77,1.5],[77,0.5],[77,1],[76,1],[76,1],[76,0.5],[76,0.5],[76,1],[74,1],[74,1],[76,1],[74,2],[79,2]];
    var C = [[77,1],[77,1],[77,1],[77,1],[77,1],[76,1],[76,1],[76,0.5],[79,0.5],[79,1],[77,1],[74,1],[72,4]];
    var song = A.concat(B, A, C);
    var spb = 60 / Math.max(40, bpm);
    var master = s.master;

    function voice(type, freq, gain, start, dur) {
      var osc = ctx.createOscillator(), g = ctx.createGain();
      osc.type = type;
      osc.frequency.value = freq;
      g.gain.setValueAtTime(0.0001, start);
      g.gain.exponentialRampToValueAtTime(gain, start + 0.012);                 // quick strike
      g.gain.exponentialRampToValueAtTime(gain * 0.35, start + dur * 0.5);      // ring...
      g.gain.exponentialRampToValueAtTime(0.0001, start + dur * 0.95 + 0.05);   // ...and fade
      osc.connect(g); g.connect(master);
      osc.start(start);
      osc.stop(start + dur + 0.1);
      osc.onended = function () {
        osc.disconnect(); g.disconnect();
        var k = s.voices.indexOf(osc); if (k >= 0) s.voices.splice(k, 1);
      };
      s.voices.push(osc);
    }

    // Schedules one pass of the song starting at time t0; returns when it ends.
    function schedulePass(t0) {
      var beat = 0;
      for (var n = 0; n < song.length; n++) {
        var freq = 440 * Math.pow(2, (song[n][0] - 69) / 12);
        var start = t0 + beat * spb, dur = song[n][1] * spb;
        voice('triangle', freq, 0.55, start, dur);          // body
        voice('sine', freq * 2, 0.18, start, dur * 0.6);    // bell overtone
        voice('sine', freq * 4.01, 0.05, start, dur * 0.3); // bright "ting"
        beat += song[n][1];
      }
      for (var b = 0; b < beat; b++) voice('sine', 3520 + (b % 2) * 220, 0.05, t0 + b * spb, 0.09);   // sleigh-bell ticks
      return t0 + beat * spb;
    }

    var length;
    s.endAt = schedulePass(ctx.currentTime + 0.08);
    length = s.endAt - ctx.currentTime;

    if (loop) {
      // Keep the next pass queued a couple of seconds ahead so the music never stops.
      s.endAt = Infinity;
      var nextStart = ctx.currentTime + 0.08 + length;
      s.timer = setInterval(function () {
        if (s.master !== master) { clearInterval(s.timer); return; }
        while (nextStart - ctx.currentTime < 3) nextStart = schedulePass(nextStart);
      }, 500);
    }
    return length;
  },

  // Sets the loudness (0..1) without restarting the music; used for muting and per-scene levels.
  JingleBells_SetVolume: function (volume) {
    var s = window.__jingleBells;
    if (!s || !s.ctx || !s.master) return;
    s.volume = Math.max(0, Math.min(1, volume));
    s.master.gain.cancelScheduledValues(s.ctx.currentTime);
    s.master.gain.setTargetAtTime(s.volume * 0.35, s.ctx.currentTime, 0.15);
  },

  // Stops the tune with a short fade.
  JingleBells_Stop: function () {
    var s = window.__jingleBells;
    if (!s || !s.ctx || !s.master) return;
    if (s.timer) { clearInterval(s.timer); s.timer = 0; }
    s.master.gain.cancelScheduledValues(s.ctx.currentTime);
    s.master.gain.setTargetAtTime(0, s.ctx.currentTime, 0.04);
    for (var i = 0; i < s.voices.length; i++) { try { s.voices[i].stop(s.ctx.currentTime + 0.3); } catch (e) {} }
    s.voices = [];
    s.master = null;
    s.endAt = 0;
  },

  // 1 while the tune is still sounding (always 1 while looping).
  JingleBells_IsPlaying: function () {
    var s = window.__jingleBells;
    return (s && s.ctx && s.master && s.ctx.currentTime < s.endAt) ? 1 : 0;
  }
});
