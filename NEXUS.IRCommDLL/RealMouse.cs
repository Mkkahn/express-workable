using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace NEXUS.IRCommDLL
{
    internal static class RealMouse
    {
        public static bool Enabled = true;
        public static double ScaleOverride = 0.0;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetCursorPos(out POINT p);

        [DllImport("user32.dll")]
        private static extern bool IsProcessDPIAware();

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        private static readonly Random R = new Random();

        private const string OverlayJs = @"
        (p) => new Promise(res => {
            var d = document.getElementById('__vcursor');
            if (!d) { res(); return; }
            var t0 = performance.now();
            function frame(now) {
                var k = (now - t0) / p.dur;
                if (k > 1) k = 1;
                var e = k < 0.5 ? 2 * k * k : 1 - Math.pow(-2 * k + 2, 2) / 2;
                var m = 1 - e;
                var x = m*m*m*p.x0 + 3*m*m*e*p.x1 + 3*m*e*e*p.x2 + e*e*e*p.x3;
                var y = m*m*m*p.y0 + 3*m*m*e*p.y1 + 3*m*e*e*p.y2 + e*e*e*p.y3;
                d.style.left = x + 'px';
                d.style.top  = y + 'px';
                if (k < 1) requestAnimationFrame(frame); else res();
            }
            requestAnimationFrame(frame);
        })";

        private const string InfoJs = @"
        () => [
            window.screenX + (window.outerWidth - window.innerWidth) / 2,
            window.screenY + (window.outerHeight - window.innerHeight),
            window.innerWidth,
            window.innerHeight,
            window.devicePixelRatio || 1
        ]";

        public static async Task MoveToAsync(IPage page, double viewportX, double viewportY)
        {
            if (!Enabled || page == null) return;
            try
            {
                double[] info = await page.EvaluateAsync<double[]>(InfoJs).ConfigureAwait(false);
                if (info == null || info.Length < 5) return;

                double scale = ScaleOverride > 0 ? ScaleOverride : (IsProcessDPIAware() ? info[4] : 1.0);
                if (scale <= 0.1) scale = 1.0;

                int originX = (int)Math.Round(info[0]);
                int originY = (int)Math.Round(info[1]);
                double vw = info[2];
                double vh = info[3];

                POINT cur;
                GetCursorPos(out cur);
                double startX = cur.X / scale - originX;
                double startY = cur.Y / scale - originY;

                if (startX < 2 || startY < 2 || startX > vw - 2 || startY > vh - 2)
                {
                    startX = R.Next((int)(vw * 0.15), Math.Max((int)(vw * 0.85), (int)(vw * 0.15) + 2));
                    startY = R.Next((int)(vh * 0.20), Math.Max((int)(vh * 0.80), (int)(vh * 0.20) + 2));
                }

                int steps = R.Next(18, 30);
                int dur = steps * R.Next(8, 14);

                double dx = viewportX - startX;
                double dy = viewportY - startY;
                double len = Math.Sqrt(dx * dx + dy * dy);
                double nx = len > 0.001 ? -dy / len : 0;
                double ny = len > 0.001 ? dx / len : 0;

                double bendMax = Math.Min(70.0, len * 0.35);
                double bend1 = R.Next((int)-bendMax, (int)bendMax + 1);
                double bend2 = R.Next((int)-bendMax, (int)bendMax + 1);

                double c1x = startX + dx / 3 + nx * bend1;
                double c1y = startY + dy / 3 + ny * bend1;
                double c2x = startX + 2 * dx / 3 + nx * bend2;
                double c2y = startY + 2 * dy / 3 + ny * bend2;

                var overlay = page.EvaluateAsync(OverlayJs, new
                {
                    x0 = startX, y0 = startY, x1 = c1x, y1 = c1y, x2 = c2x, y2 = c2y,
                    x3 = viewportX, y3 = viewportY, dur
                });

                int perStep = Math.Max(1, dur / steps);
                for (int i = 1; i <= steps; i++)
                {
                    double t = (double)i / steps;
                    double e = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
                    double m = 1 - e;
                    double vx = m * m * m * startX + 3 * m * m * e * c1x + 3 * m * e * e * c2x + e * e * e * viewportX + R.Next(-1, 2);
                    double vy = m * m * m * startY + 3 * m * m * e * c1y + 3 * m * e * e * c2y + e * e * e * viewportY + R.Next(-1, 2);
                    SetCursorPos((int)Math.Round((originX + vx) * scale), (int)Math.Round((originY + vy) * scale));
                    Thread.Sleep(perStep);
                }
                SetCursorPos((int)Math.Round((originX + viewportX) * scale), (int)Math.Round((originY + viewportY) * scale));

                try { await overlay.ConfigureAwait(false); } catch { }
            }
            catch { }
        }
    }
}