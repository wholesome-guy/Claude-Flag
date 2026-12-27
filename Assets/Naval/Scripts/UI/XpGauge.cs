using System.Collections.Generic;
using UnityEngine;

namespace Naval
{
    /// <summary>
    /// The captain's XP as a brass pressure gauge (top left of the run HUD). Built for anticipation:
    /// XP flies from the ship into the dial as gold sparks and only moves the needle when it lands; a pale
    /// ghost mark shows where the needle is heading; past 80% the dial glows, the needle trembles and steam
    /// leaks; at full the needle pins, holds a beat, then the valve blows (the level-up). Banked levels wait
    /// beside it as face-down cards. Everything runs on unscaled time (the sea slows for upgrade moments).
    /// </summary>
    public class XpGauge
    {
        /// <summary>The dial's centre in UI coordinates, from the last draw: where sparks fly to.</summary>
        public Vector2 Hub { get; private set; } = new(60f, 60f);
        /// <summary>The valve blew: the new level. RunHUD shows the LEVEL pop and plays the fanfare.</summary>
        public System.Action<int> Burst;

        const float TensionFrom = 0.78f, HoldTime = 0.3f, FlightTime = 0.42f;

        class Spark { public Vector2 from, ctrl; public float age, delay, dur, amount; }
        class Puff { public Vector2 pos, vel; public float age, life, size; }

        readonly List<Spark> sparks = new();
        readonly List<Puff> puffs = new();
        int level = -1;          // what the dial shows, a step behind the captain while sparks are in flight
        float xp, numShown;
        float needle, needleVel, kick, hold = -1f, burstAt = -99f, lastTick = -99f, puffDebt;
        bool creaked;
        int shownCards;
        float gearSpin;
        readonly List<float> cardBorn = new();

        float Now => Time.unscaledTime;
        float ToNext => Captain.XPFor(level);
        /// <summary>0 at rest, 1 with the needle against the stop.</summary>
        float Tension => Mathf.InverseLerp(TensionFrom, 1f, needle);

        public void Reset()
        {
            level = -1; sparks.Clear(); puffs.Clear(); hold = -1f; needleVel = 0f; shownCards = 0; cardBorn.Clear();
        }

        /// <summary>XP gained by the captain: sparks from <paramref name="from"/> (UI coordinates) into the dial.
        /// Off screen (or no ship to fly from), it goes straight in.</summary>
        public void Gain(float amount, Vector2? from)
        {
            if (amount <= 0f || level < 0) return;
            if (from == null) { xp += amount; return; }
            int n = Mathf.Clamp(Mathf.RoundToInt(2f + Mathf.Sqrt(amount) * 0.7f), 3, 9);
            for (int i = 0; i < n; i++)
            {
                var f = from.Value + Random.insideUnitCircle * 10f;
                var mid = (f + Hub) * 0.5f;
                sparks.Add(new Spark
                {
                    from = f, amount = amount / n, delay = i * 0.045f, dur = FlightTime + Random.Range(-0.05f, 0.08f),
                    // Bow out sideways and up, so they arc into the dial rather than slide in a line.
                    ctrl = mid + new Vector2(Random.Range(-140f, 140f), Random.Range(-160f, -40f)),
                });
            }
        }

        public void Update(Captain me)
        {
            float dt = Time.unscaledDeltaTime;
            if (level < 0) { level = me.Level; xp = numShown = me.XP; needle = xp / ToNext; }

            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.age += dt;
                if (s.age < s.delay + s.dur) continue;
                xp += s.amount;
                kick = 1f;
                sparks.RemoveAt(i);
                if (Now - lastTick > 0.05f)
                {
                    // Each landing ticks a little higher as the dial fills.
                    lastTick = Now;
                    Sfx.Play(Sfx.Kind.Sparkle, me.transform.position, 0.22f + 0.25f * Tension, 0.8f + 0.9f * Mathf.Clamp01(xp / ToNext));
                }
            }

            // Full: pin the needle and hold a beat, then blow the valve.
            if (hold < 0f && xp >= ToNext - 0.001f) hold = 0f;
            if (hold >= 0f)
            {
                hold += dt;
                if (hold >= HoldTime)
                {
                    hold = -1f;
                    xp = Mathf.Max(0f, xp - ToNext);
                    level++;
                    burstAt = Now;
                    creaked = false;
                    numShown = 0f;
                    for (int k = 0; k < 16; k++)
                    {
                        float a = Random.Range(0f, Mathf.PI * 2f);
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        puffs.Add(new Puff { pos = Hub + d * 30f, vel = d * Random.Range(60f, 150f), life = Random.Range(0.5f, 0.9f), size = Random.Range(10f, 20f) });
                    }
                    Sfx.Play(Sfx.Kind.Gust, me.transform.position, 0.7f, 1.3f);
                    Burst?.Invoke(level);
                }
            }

            // Nothing in flight: the dial agrees with the captain (a new run, a join, rounding).
            if (sparks.Count == 0 && hold < 0f && (level != me.Level || Mathf.Abs(xp - me.XP) > 0.01f))
            {
                if (level != me.Level) { level = me.Level; numShown = me.XP; }
                xp = me.XP;
            }

            // The needle on a spring: it overshoots a touch and settles, like a real gauge.
            float target = hold >= 0f ? 1f : Mathf.Clamp01(xp / ToNext);
            needleVel += (target - needle) * 190f * dt;
            needleVel *= Mathf.Exp(-13f * dt);
            needle = Mathf.Clamp(needle + needleVel * dt, -0.02f, 1.03f);

            float diff = xp - numShown;
            numShown = Mathf.MoveTowards(numShown, xp, Mathf.Max(ToNext * 0.6f, Mathf.Abs(diff) * 8f) * dt);
            kick = Mathf.Max(0f, kick - dt * 6f);
            // The gear always turns slowly, and spins up while levels wait to be picked.
            gearSpin += dt * (me.PendingLevels > 0 ? 70f : 18f);

            if (!creaked && Tension > 0.25f)
            {
                creaked = true;   // once per level: the dial is close
                Sfx.Play(Sfx.Kind.Creak, me.transform.position, 0.45f, 1.15f);
            }

            // Steam leaks from the top as it nears full.
            puffDebt += Tension * Tension * 7f * dt + (hold >= 0f ? 25f * dt : 0f);
            while (puffDebt >= 1f)
            {
                puffDebt -= 1f;
                puffs.Add(new Puff
                {
                    pos = Hub + new Vector2(Random.Range(-8f, 8f), -36f),
                    vel = new Vector2(Random.Range(-25f, 25f), Random.Range(-60f, -30f)),
                    life = Random.Range(0.6f, 1.1f), size = Random.Range(6f, 12f),
                });
            }
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.age += dt;
                p.pos += p.vel * dt;
                p.vel *= Mathf.Exp(-2.5f * dt);
                if (p.age >= p.life) puffs.RemoveAt(i);
            }
        }

        // ---------- drawing ----------

        /// <summary>The dial in the square <paramref name="r"/>. With the Steampunk pack's gauge art, the art is cut
        /// off at <paramref name="clip"/> (its gears and pipe reach past the dial).</summary>
        public void DrawDial(Rect r, Rect clip)
        {
            if (level < 0) return;
            float t = Now, ten = Tension;
            float sinceBurst = t - burstAt;
            // Pinned: the whole dial rattles. Just blown: it punches out and settles.
            Vector2 shake = hold >= 0f ? Random.insideUnitCircle * 2.2f : Vector2.zero;
            float punch = 1f + 0.18f * Mathf.Exp(-sinceBurst * 7f) * Mathf.Cos(sinceBurst * 22f) * (sinceBurst < 1.2f ? 1f : 0f) + 0.04f * kick;
            var c = r.center + shake;
            Hub = r.center;
            float R = r.width * 0.5f * punch;

            // Glow behind it: warms with tension, flares on the burst.
            float pulse = 0.6f + 0.4f * Mathf.Sin(t * (5f + 12f * ten));
            float glow = ten * 0.4f * pulse + Mathf.Clamp01(1f - sinceBurst * 2f) * 0.8f + kick * 0.12f;
            if (glow > 0.01f)
            {
                float gr = R * (1.25f + 0.1f * pulse * ten);
                UIKit.Box(new Rect(c.x - gr, c.y - gr, gr * 2f, gr * 2f), new Color(1f, 0.72f, 0.3f, glow * 0.5f), gr);
            }

            float u = r.width / 80f;   // sizes below were tuned on an 80-unit dial
            var lib = UIKit.Steam;
            bool pack = lib != null && lib.uiGauge != null && lib.uiGaugeNeedle != null;
            // The pack's brass rim is wider than the drawn one: shrink its glass so the rim sits inside the box.
            float fr = pack ? R * 0.74f : R * 0.86f;
            if (pack)
            {
                // The pack's brass gauge, its own marks wiped off the glass; the gears and pipe are cut off at the
                // box's dark inside.
                float k = fr / GaugeGlassR, rim = GaugeRimR * k;
                UIKit.Box(new Rect(c.x - rim + 1f, c.y - rim + 3f, rim * 2f, rim * 2f), new Color(0f, 0f, 0f, 0.4f), rim);
                var face = CleanGauge(lib.uiGauge);
                DrawClipped(face, new Rect(0f, 0f, face.width, face.height), c, GaugeFace, k, clip);
            }
            else
            {
                // Brass bezel, dark face.
                UIKit.Box(new Rect(c.x - R + 1f, c.y - R + 3f, R * 2f, R * 2f), new Color(0f, 0f, 0f, 0.4f), R);
                UIKit.Plate(new Rect(c.x - R, c.y - R, R * 2f, R * 2f), UIKit.GoldDeep, R);
                UIKit.Plate(new Rect(c.x - fr, c.y - fr, fr * 2f, fr * 2f), new Color(0.12f, 0.06f, 0.05f, 1f), fr);
                UIKit.Outline(new Rect(c.x - fr, c.y - fr, fr * 2f, fr * 2f), UIKit.WithAlpha(UIKit.Gold, 0.5f), 1f, fr);
            }

            // Ticks round a 270-degree sweep. Lit up to the needle; the band to the ghost mark glimmers.
            float ghost = Mathf.Clamp01((xp + InFlight()) / ToNext);
            const int ticks = 28;
            var m = GUI.matrix;
            for (int i = 0; i < ticks; i++)
            {
                float v = i / (ticks - 1f);
                bool red = v >= TensionFrom, major = i % 3 == 0;
                Color col;
                if (pack)
                {
                    // On the pale glass: unlit marks in solid dark ink, lit ones in bright gold and red with a dark
                    // edge (drawn below), so both read clearly against the light face.
                    if (v <= needle + 0.001f) col = red ? Color.Lerp(UIKit.CrimsonBright, new Color(1f, 0.45f, 0.2f), pulse * ten) : new Color(1f, 0.72f, 0.12f);
                    else if (v <= ghost) col = new Color(1f, 0.97f, 0.85f, 0.75f + 0.25f * Mathf.Sin(t * 14f + i));
                    else col = red ? UnlitDanger : Unlit;
                }
                else if (v <= needle + 0.001f) col = red ? Color.Lerp(UIKit.CrimsonBright, new Color(1f, 0.55f, 0.3f), pulse * ten) : UIKit.Gold;
                else if (v <= ghost) col = UIKit.WithAlpha(UIKit.Cream, 0.45f + 0.35f * Mathf.Sin(t * 14f + i));
                else col = red ? UIKit.WithAlpha(UIKit.Crimson, 0.85f) : UIKit.WithAlpha(UIKit.GoldDeep, 0.45f);
                float len = fr * (major ? 0.26f : 0.17f) * (pack ? 0.7f : 1f), w = (major ? 3f : 2f) * u;
                Rotate(m, 135f + 270f * v + 90f, c);
                if (pack && v <= ghost)
                {
                    float e = 0.8f * u;
                    UIKit.Box(new Rect(c.x - w * 0.5f - e, c.y - fr * 0.9f - e, w + e * 2f, len + e * 2f), new Color(0.15f, 0.07f, 0.03f, 0.9f), 1f);
                }
                UIKit.Box(new Rect(c.x - w * 0.5f, c.y - fr * 0.9f, w, len), col, 1f);
            }

            // The level badge in the gap at the bottom: the brass gear with the number in gold, always turning
            // (faster while levels wait), punching up when the valve blows.
            GUI.matrix = m;
            float lp = 1f + 0.35f * Mathf.Exp(-sinceBurst * 6f) * (sinceBurst < 1.5f ? 1f : 0f);
            float bs = fr * 0.72f * lp;
            var badge = new Rect(c.x - bs * 0.5f, c.y + fr * 0.6f - bs * 0.5f, bs, bs);
            UIKit.LevelBadge(badge, level, gearSpin);
            GUI.matrix = m;

            // The needle, trembling as it nears the stop and rattling while pinned.
            float tremble = ten * 1.6f * Mathf.Sin(t * 47f) + (hold >= 0f ? Random.Range(-3.5f, 3.5f) : 0f);
            if (pack)
            {
                // The pack's gold needle, turned from its own slant to the reading, its base just behind the hub.
                float ang = 135f + 270f * needle + tremble;
                Rotate(m, ang - NeedleSlant, c);
                float k = fr / NeedleLen;
                var d = new Vector2(Mathf.Cos(NeedleSlant * Mathf.Deg2Rad), Mathf.Sin(NeedleSlant * Mathf.Deg2Rad));
                var sp = lib.uiGaugeNeedle;
                var origin = c - d * fr * 0.12f - NeedleBase * k;
                UIKit.Sprite(new Rect(origin.x, origin.y, sp.rect.width * k, sp.rect.height * k), sp);
                GUI.matrix = m;
                // Crimson hub cap with a thin gold rim.
                float hr2 = fr * 0.14f;
                UIKit.Plate(new Rect(c.x - hr2, c.y - hr2, hr2 * 2f, hr2 * 2f), UIKit.Crimson, hr2);
                UIKit.Outline(new Rect(c.x - hr2, c.y - hr2, hr2 * 2f, hr2 * 2f), UIKit.Gold, 1f, hr2);
                float fl = Mathf.Clamp01(1f - sinceBurst * 4f);
                if (fl > 0f) UIKit.Box(new Rect(c.x - R, c.y - R, R * 2f, R * 2f), new Color(1f, 0.96f, 0.85f, fl * 0.7f), R);
                return;
            }
            Rotate(m, 135f + 270f * needle + 90f + tremble, c);
            // It reaches across the whole tick band and has a dark outline and shadow, so it reads as lying on
            // top of the markings (a shorter, unoutlined needle blended into the lit ticks it pointed at).
            float nl = fr * 0.94f, nw = 3f * u, ol = 1.2f * u, tail = fr * 0.2f;
            UIKit.Box(new Rect(c.x - nw * 0.5f - ol + 2f * u, c.y - nl - ol + 2f * u, nw + ol * 2f, nl + tail + ol * 2f), new Color(0f, 0f, 0f, 0.4f), nw);
            UIKit.Box(new Rect(c.x - nw * 0.5f - ol, c.y - nl - ol, nw + ol * 2f, nl + tail + ol * 2f), new Color(0.06f, 0.02f, 0.02f, 0.95f), nw);
            UIKit.Box(new Rect(c.x - nw * 0.5f, c.y - nl, nw, nl + tail), UIKit.Cream, nw * 0.5f);
            UIKit.Box(new Rect(c.x - nw * 0.5f, c.y - nl, nw, nl * 0.3f), UIKit.CrimsonBright, nw * 0.5f);
            GUI.matrix = m;
            float hr = fr * 0.13f;
            UIKit.Plate(new Rect(c.x - hr, c.y - hr, hr * 2f, hr * 2f), UIKit.Gold, hr);

            // Glass: a soft highlight across the top.
            UIKit.Box(new Rect(c.x - fr * 0.6f, c.y - fr * 0.85f, fr * 1.2f, fr * 0.45f), new Color(1f, 1f, 1f, 0.05f), fr * 0.4f);

            // White flash as the valve blows.
            float flash = Mathf.Clamp01(1f - sinceBurst * 4f);
            if (flash > 0f) UIKit.Box(new Rect(c.x - R, c.y - R, R * 2f, R * 2f), new Color(1f, 0.96f, 0.85f, flash * 0.7f), R);
        }

        /// <summary>Steam and the flying sparks: drawn last so they pass over the rest of the HUD.</summary>
        public void DrawOverlay()
        {
            foreach (var p in puffs)
            {
                float k = p.age / p.life, s = p.size * (1f + k * 1.5f);
                UIKit.Box(new Rect(p.pos.x - s * 0.5f, p.pos.y - s * 0.5f, s, s), new Color(0.97f, 0.94f, 0.88f, 0.4f * (1f - k)), s * 0.5f);
            }
            foreach (var s in sparks)
            {
                if (s.age < s.delay) continue;
                for (int j = 3; j >= 0; j--)
                {
                    // A short trail behind each spark.
                    float tt = Mathf.Clamp01((s.age - s.delay - j * 0.025f) / s.dur);
                    float e = tt * tt;   // speeds up as the dial pulls it in
                    var p = Bezier(s.from, s.ctrl, Hub, e);
                    float sz = (j == 0 ? 9f : 7f - j * 1.5f);
                    var col = j == 0 ? new Color(1f, 0.95f, 0.7f, 1f) : new Color(1f, 0.75f, 0.3f, 0.5f - j * 0.12f);
                    if (j == 0) UIKit.Box(new Rect(p.x - sz, p.y - sz, sz * 2f, sz * 2f), new Color(1f, 0.7f, 0.25f, 0.3f), sz);
                    UIKit.Box(new Rect(p.x - sz * 0.5f, p.y - sz * 0.5f, sz, sz), col, sz * 0.5f);
                }
            }
        }

        /// <summary>Banked levels as a fan of face-down cards whose bottom-right corner is <paramref name="corner"/>,
        /// each dropping in with a bounce. <paramref name="eager"/> (the upgrade is seconds away) makes them jitter.</summary>
        public void DrawBank(Vector2 corner, int pending, bool eager)
        {
            while (shownCards < pending) { cardBorn.Add(Now); shownCards++; }
            while (shownCards > pending) { cardBorn.RemoveAt(cardBorn.Count - 1); shownCards--; }
            if (pending <= 0) return;
            const float cw = 16f, ch = 22f, step = 8f;
            int show = Mathf.Min(pending, 6);
            float x0 = corner.x - cw - (show - 1) * step;
            var m = GUI.matrix;
            for (int i = 0; i < show; i++)
            {
                float age = Now - cardBorn[i];
                float drop = age < 0.35f ? Mathf.Lerp(-10f, 0f, age / 0.35f) : 0f;
                float bounce = age >= 0.35f && age < 0.8f ? -5f * Mathf.Exp(-(age - 0.35f) * 9f) * Mathf.Abs(Mathf.Sin((age - 0.35f) * 18f)) : 0f;
                float jit = eager ? Mathf.Sin(Now * 30f + i * 2f) * 1.5f : Mathf.Sin(Now * 2.5f + i) * 0.6f;
                var cr = new Rect(x0 + i * step, corner.y - ch + drop + bounce + jit, cw, ch);
                Rotate(m, -12f + i * 6f, cr.center);
                UIKit.Box(new Rect(cr.x + 1f, cr.y + 2f, cw, ch), new Color(0f, 0f, 0f, 0.45f), 2f);
                UIKit.Plate(cr, UIKit.Crimson, 2f);
                UIKit.Outline(cr, UIKit.Gold, 1f, 2f);
                UIKit.Text(cr, "?", 11, UIKit.Gold, true, TextAnchor.MiddleCenter);
                GUI.matrix = m;
            }
            if (pending > show) UIKit.Text(new Rect(x0 - 30f, corner.y - ch, 26f, ch), $"+{pending - show}", 11, UIKit.Gold, true, TextAnchor.MiddleRight);
        }

        /// <summary>Turn what's drawn next by <paramref name="deg"/> about <paramref name="pivot"/>, on top of
        /// <paramref name="m"/>. GUIUtility.RotateAroundPivot ignores the UI scale in GUI.matrix, so at any scale
        /// but 1 it turns about the wrong point (the ticks came out off centre).</summary>
        static void Rotate(Matrix4x4 m, float deg, Vector2 pivot) =>
            GUI.matrix = m * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, deg), Vector3.one) * Matrix4x4.Translate(-pivot);

        // The pack gauge art, measured in its sprite (pixels from the sprite's top-left): the glass face's centre
        // and radius, and the needle's base point, slant (degrees, screen-down positive) and length base to tip.
        static readonly Vector2 GaugeFace = new(279f, 143.5f);
        const float GaugeGlassR = 112f, GaugeRimR = 141f;

        // Unlit ticks on the pack's pale glass: muted pewter, and a dusty rose for the danger zone (picked over slate
        // and faded brass; the first dark brown was too heavy).
        static readonly Color Unlit = new(0.50f, 0.47f, 0.43f, 0.8f);
        static readonly Color UnlitDanger = new(0.58f, 0.38f, 0.36f, 0.8f);

        static Texture2D cleanGauge;

        /// <summary>The gauge sprite as its own texture with the 8 printed marks wiped off the glass: across the band
        /// they sit in, each pixel is blended between the glass just inside and just outside it at the same angle.
        /// Built once at runtime, so the third-party art stays untouched.</summary>
        public static Texture2D CleanGauge(Sprite s)
        {
            if (cleanGauge != null) return cleanGauge;
            var tr = s.textureRect;
            int w = (int)tr.width, h = (int)tr.height;
            // The pack texture isn't readable: copy it through a render texture.
            var rt = RenderTexture.GetTemporary(s.texture.width, s.texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(s.texture, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            // Linear: the bytes read back are already the colours as shown. Marked sRGB, they were decoded a second
            // time and the whole gauge drew much darker (glass 94,118,128 on screen instead of 165,178,184).
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp };
            tex.ReadPixels(new Rect(tr.x, tr.y, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            var src = tex.GetPixels();
            var dst = (Color[])src.Clone();
            // Face centre in texture pixels (y up); the marks run from radius ~84 to ~107.
            float cx = GaugeFace.x, cy = h - GaugeFace.y;
            const float rIn = 81f, rOut = 109f;
            // A small averaged patch, so single noisy pixels don't streak along the radius.
            Color At(float x, float y)
            {
                Color sum = Color.clear;
                for (int oy = -2; oy <= 2; oy++)
                    for (int ox = -2; ox <= 2; ox++)
                    {
                        int ix = Mathf.Clamp(Mathf.RoundToInt(x) + ox, 0, w - 1), iy = Mathf.Clamp(Mathf.RoundToInt(y) + oy, 0, h - 1);
                        sum += src[iy * w + ix];
                    }
                return sum / 25f;
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy, rr = Mathf.Sqrt(dx * dx + dy * dy);
                    if (rr <= rIn || rr >= rOut) continue;
                    float ux = dx / rr, uy = dy / rr;
                    var glass = Color.Lerp(At(cx + ux * rIn, cy + uy * rIn), At(cx + ux * rOut, cy + uy * rOut), (rr - rIn) / (rOut - rIn));
                    // Only the marks change: pixels clearly darker than the glass around them. The rest keeps its
                    // own texture.
                    var o = src[y * w + x];
                    float dark = glass.grayscale - o.grayscale;
                    if (dark > 0.02f) dst[y * w + x] = Color.Lerp(o, glass, Mathf.Clamp01(dark / 0.06f));
                }
            tex.SetPixels(dst);
            tex.Apply();
            return cleanGauge = tex;
        }
        static readonly Vector2 NeedleBase = new(5.5f, 3f);
        const float NeedleSlant = 73.1f, NeedleLen = 82.6f;

        /// <summary>Draw the <paramref name="tr"/> part of <paramref name="tex"/> (texture pixels) scaled by <paramref name="k"/>,
        /// with its point <paramref name="anchor"/> (pixels from its top-left) on <paramref name="at"/>, cut off outside
        /// <paramref name="clip"/>.</summary>
        static void DrawClipped(Texture tex, Rect tr, Vector2 at, Vector2 anchor, float k, Rect clip)
        {
            var full = new Rect(at.x - anchor.x * k, at.y - anchor.y * k, tr.width * k, tr.height * k);
            float x0 = Mathf.Max(full.x, clip.x), x1 = Mathf.Min(full.xMax, clip.xMax);
            float y0 = Mathf.Max(full.y, clip.y), y1 = Mathf.Min(full.yMax, clip.yMax);
            if (x1 <= x0 || y1 <= y0) return;
            // Screen y runs down, texture v runs up.
            float u0 = tr.x + (x0 - full.x) / k, u1 = tr.x + (x1 - full.x) / k;
            float v1 = tr.yMax - (y0 - full.y) / k, v0 = tr.yMax - (y1 - full.y) / k;
            GUI.DrawTextureWithTexCoords(new Rect(x0, y0, x1 - x0, y1 - y0), tex,
                new Rect(u0 / tex.width, v0 / tex.height, (u1 - u0) / tex.width, (v1 - v0) / tex.height), true);
        }

        float InFlight()
        {
            float f = 0f;
            foreach (var s in sparks) f += s.amount;
            return f;
        }

        static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }
    }
}
