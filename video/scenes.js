// One function per scene in script.md. Laid out for the 16:9 frame (1920 x 1080).
// App screens in assets/ come from RehabLens.EditorTools.UiSnapshot: Editor previews with
// sample data and a stand-in figure where the camera image would be. Scenes that show them say so.

const PREVIEW_NOTE = 'App screens: Unity Editor previews with sample data';

function heading(s, text) {
  s.camera([]); // keep headed scenes still, so the automatic camera never cuts off a screen
  s.text(text, { x: 140, y: 190, align: 'left', size: 72, font: 'display', weight: 700, at: 0 });
}

function phone(s, file, x, at, h = 760) {
  return s.image(`assets/${file}`, { x, y: 520, h, frame: 'phone', at });
}

function note(s, text = PREVIEW_NOTE) {
  s.text(text, { x: 140, y: 985, align: 'left', size: 32, color: 'muted', at: 0.3 });
}

// MediaPipe's 33 landmarks, as an illustration of a standing person facing the camera.
// Index order matches Core/PoseLandmark.cs. Coordinates are relative to the figure's centre.
const POINTS = [
  [0, -300],
  [12, -318], [24, -319], [36, -318], [-12, -318], [-24, -319], [-36, -318],
  [52, -304], [-52, -304], [16, -278], [-16, -278],
  [105, -200], [-105, -200], [150, -75], [-150, -75], [178, 45], [-178, 45],
  [196, 82], [-196, 82], [182, 94], [-182, 94], [160, 72], [-160, 72],
  [65, 50], [-65, 50], [80, 215], [-80, 215], [92, 370], [-92, 370],
  [80, 396], [-80, 396], [136, 404], [-136, 404],
];
const BONES = [
  [11, 12], [11, 13], [13, 15], [15, 19], [15, 17], [15, 21], [12, 14], [14, 16], [16, 20], [16, 18], [16, 22],
  [11, 23], [12, 24], [23, 24], [23, 25], [25, 27], [27, 29], [29, 31], [27, 31], [24, 26], [26, 28], [28, 30],
  [30, 32], [28, 32], [0, 2], [2, 7], [0, 5], [5, 8], [9, 10],
];

export default {
  problem(s) {
    s.title('RehabLens', { y: 250, size: 150, at: -1 });
    s.text('Exercise coaching with your phone camera', { y: 375, size: 52, color: 'muted', at: -1 });
    s.box('Who counts your reps?', { id: 'count', x: 560, y: 600, size: 48, icon: 'repeat', color: 'orange', at: 'count' });
    s.box('Who checks your form?', { id: 'form', x: 1360, y: 600, size: 48, icon: 'eye', color: 'orange', at: 'check' });
    s.box('Your phone camera', { id: 'cam', x: 960, y: 850, size: 52, icon: 'smartphone', color: 'accent', at: '#app' });
    s.arrow('cam', 'count', { at: 'both' });
    s.arrow('cam', 'form', { at: 'both' });
  },

  choose(s) {
    heading(s, 'Pick an exercise');
    s.list([
      { text: '10 exercises', at: '#ten' },
      { text: 'How to do each one', at: '#how' },
      { text: 'Where to put the phone', at: '#place' },
    ], { x: 140, y: 400, width: 760, size: 52, bullet: 'check', gap: 40 });
    phone(s, 'home.png', 1200, 0.2);
    phone(s, 'intro_squat.png', 1630, '#how');
    note(s);
  },

  ready(s) {
    heading(s, 'Getting ready');
    s.list([
      { text: 'Enough light', at: '#light' },
      { text: 'Right distance', at: '#distance' },
      { text: 'Right camera angle', at: '#angle' },
      { text: '3, 2, 1', at: '#countdown' },
    ], { x: 140, y: 380, width: 760, size: 52, bullet: 'check', gap: 36 });
    phone(s, 'session_ready.png', 1200, 0.2);
    phone(s, 'session_countdown.png', 1630, '#countdown');
    note(s);
  },

  track(s) {
    heading(s, 'Finding your body');
    s.draw({ x: 560, y: 590, at: 0.2, box: { x: 0, y: 40, w: 420, h: 760 } }, (ctx) => {
      ctx.lineCap = 'round';
      ctx.strokeStyle = s.color('muted');
      ctx.lineWidth = 6;
      for (const [a, b] of BONES) {
        ctx.beginPath();
        ctx.moveTo(POINTS[a][0], POINTS[a][1]);
        ctx.lineTo(POINTS[b][0], POINTS[b][1]);
        ctx.stroke();
      }
      const shown = Math.round(s.p('#points', 1.8, 'linear') * POINTS.length);
      ctx.fillStyle = s.color('accent');
      for (let i = 0; i < shown; i++) {
        ctx.beginPath();
        ctx.arc(POINTS[i][0], POINTS[i][1], i <= 10 ? 5 : 11, 0, Math.PI * 2);
        ctx.fill();
      }
    });
    s.number(33, { x: 1330, y: 420, size: 220, dur: 1.8, color: 'accent', at: '#points' });
    s.text('body points (illustration)', { x: 1330, y: 580, size: 48, color: 'muted', at: '#points' });
    s.box('Runs on the phone. No video upload.', { x: 1330, y: 790, size: 46, icon: 'lock', color: 'green', maxWidth: 900, at: '#local' });
  },

  count(s) {
    heading(s, 'Counting a squat');
    const x0 = 200, x1 = 1380, yTop = 340, yBottom = 860;
    // Knee angle in degrees: 180 at the top of the plot, 80 at the bottom.
    const Y = (deg) => yTop + ((180 - deg) / 100) * (yBottom - yTop);
    // Three squats: standing (172) down to 90 and back.
    const angle = (p) => 131 + 41 * Math.cos(p * 3 * Math.PI * 2);
    const start = s.time('#knee');
    const drawFor = Math.max(3, s.dur - start - 0.8);
    const progress = () => s.clamp((s.t - start) / drawFor, 0, 1);

    s.draw({ at: 0.2, box: { x: 790, y: 600, w: 1180, h: 520 } }, (ctx) => {
      const line = (deg, color) => {
        ctx.strokeStyle = s.color(color);
        ctx.lineWidth = 4;
        ctx.setLineDash([18, 14]);
        ctx.beginPath();
        ctx.moveTo(x0, Y(deg));
        ctx.lineTo(x1, Y(deg));
        ctx.stroke();
        ctx.setLineDash([]);
      };
      line(165, 'green');
      line(100, 'orange');
      const end = progress();
      ctx.strokeStyle = s.color('accent');
      ctx.lineWidth = 10;
      ctx.lineJoin = 'round';
      ctx.beginPath();
      for (let i = 0; i <= 240; i++) {
        const p = (i / 240) * end;
        const x = x0 + p * (x1 - x0);
        if (i === 0) ctx.moveTo(x, Y(angle(p)));
        else ctx.lineTo(x, Y(angle(p)));
      }
      ctx.stroke();
    });

    s.text('Standing: 165°', { x: 1430, y: Y(165), align: 'left', size: 42, at: '#up' });
    s.text('Deep enough: 100°', { x: 1430, y: Y(100), align: 'left', size: 42, at: '#deep' });
    s.text('Knee angle over time (illustration, starting limits)', { x: 200, y: 930, align: 'left', size: 32, color: 'muted', at: '#knee' });

    // A rep counts each time the curve climbs back above the standing line.
    const reps = [1, 2, 3].filter((n) => progress() * 3 >= n - 0.1).length;
    s.text(`Reps: ${reps}`, { x: 1620, y: 190, size: 72, font: 'display', weight: 700, color: 'accent', at: '#knee' });
  },

  feedback(s) {
    heading(s, 'Live form feedback');
    s.list([
      { text: 'Red screen edges and a banner', at: '#red' },
      { text: 'An alert sound', at: '#sound' },
      { text: 'A spoken tip', at: 'spoken' },
      { text: 'Vibration', at: '#buzz' },
    ], { x: 140, y: 380, width: 860, size: 52, bullet: 'check', gap: 36 });
    phone(s, 'session_fault.png', 1420, 0.2, 820);
    note(s);
  },

  history(s) {
    heading(s, 'Your progress');
    s.list([
      { text: 'Reps and form score', at: '#reps' },
      { text: 'Saved on your phone', at: '#saved' },
      { text: 'Charts', at: '#charts' },
      { text: 'CSV export for spreadsheets', at: '#export' },
    ], { x: 140, y: 380, width: 760, size: 52, bullet: 'check', gap: 36 });
    phone(s, 'summary.png', 1200, 0.2);
    phone(s, 'history.png', 1630, '#saved');
    note(s);
  },

  team(s) {
    heading(s, 'Built in Unity, in four parts');
    const parts = [
      { n: 'Part 1', text: 'Camera and pose tracking', icon: 'camera', x: 560, y: 480, at: '#one' },
      { n: 'Part 2', text: 'Exercise engine and coaching', icon: 'activity', x: 1360, y: 480, at: '#two' },
      { n: 'Part 3', text: 'Live session and interface', icon: 'monitor-smartphone', x: 560, y: 750, at: '#three' },
      { n: 'Part 4', text: 'History, data and screens', icon: 'database', x: 1360, y: 750, at: '#four' },
    ];
    for (const p of parts) {
      s.box(`${p.n}\n${p.text}`, { x: p.x, y: p.y, w: 740, h: 230, size: 44, maxWidth: 700, icon: p.icon, color: 'accent', at: p.at });
    }
  },

  outro(s) {
    s.title('RehabLens', { y: 360, size: 150, at: 0 });
    s.text('Counts your reps', { x: 600, y: 540, size: 60, at: 'counts' });
    s.text('Checks your form', { x: 1320, y: 540, size: 60, at: 'checks' });
    s.box('Not a medical device. Stop if you feel pain.', { y: 760, size: 48, icon: 'triangle-alert', color: 'orange', maxWidth: 1400, at: '#safety' });
  },
};
