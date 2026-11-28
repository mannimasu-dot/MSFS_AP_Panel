using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace MSFS_AP_Panel
{
    // Compass-like tape for displaying airspeed (knots).
    // Works like HeadingTape, but without red markers for cardinal values.
    public class AirspeedTape : Control
    {
        private double valueKnots = 0.0;
        private int visibleSpan = 60; // Total span in knots (e.g. 60 => +/-30) - matched to HeadingTape
        private readonly int majorTick = 10;
        private readonly int minorTick = 1;

        public AirspeedTape()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Color.FromArgb(34, 34, 34);
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        }

        [Category("Appearance")]
        [Description("Current airspeed value in knots")]
        [DefaultValue(0.0)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public double Value
        {
            get => valueKnots;
            set
            {
                double v = value;
                if (Math.Abs(valueKnots - v) > 0.01) // do not repaint too often
                {
                    valueKnots = v;
                    Invalidate();
                }
            }
        }

        [Category("Appearance")]
        [Description("Wie viele Einheiten insgesamt sichtbar sind (Breite des Tapes)")]
        [DefaultValue(60)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int VisibleSpan
        {
            get => visibleSpan;
            set
            {
                if (value < 4) value = 4;
                visibleSpan = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.Clear(BackColor);

            int w = Width;
            int h = Height;

            // Center X position
            int cx = w / 2;

            // Background frame with slightly rounded corners
            using var penFrame = new Pen(Color.FromArgb(80, 80, 80), 1f);
            using var brushBg = new SolidBrush(Color.FromArgb(28, 28, 28));
            g.FillRectangle(brushBg, 0, 0, w, h);
            g.DrawRectangle(penFrame, 0, 0, w - 1, h - 1);

            // Pixels per unit
            float pxPerUnit = (float)w / visibleSpan;

            // Range: center - halfSpan .. center + halfSpan
            int half = visibleSpan / 2;
            int roundedValue = (int)Math.Round(Value);

            for (int d = -half; d <= half; d += minorTick)
            {
                // Exactly like HeadingTape: position depends only on d, not on the fractional part of Value.
                float x = cx + d * pxPerUnit;
                if (x < -10 || x > w + 10) continue;

                int labelVal = roundedValue + d;
                bool isMajor = (labelVal % majorTick) == 0;
                int tickH = isMajor ? Math.Max(10, h / 3) : Math.Max(4, h / 6);
                int y1 = h - tickH - 6;
                int y2 = h - 6;

                Color tickColor = ForeColor; // no red markers
                using var pen = new Pen(tickColor, isMajor ? 2f : 1f);
                g.DrawLine(pen, x, y1, x, y2);

                if (isMajor)
                {
                    string label = labelVal.ToString();
                    using var lblFont = new Font(Font.FontFamily, 10F, FontStyle.Bold);
                    var sz = g.MeasureString(label, lblFont);
                    using var brush = new SolidBrush(ForeColor);
                    g.DrawString(label, lblFont, brush, x - sz.Width / 2f, y1 - sz.Height - 2);
                }
            }

            // center marker: small light green triangle at the bottom edge, tip pointing up
            using var brushTri = new SolidBrush(Color.LightGreen);
            using var penTri = new Pen(Color.FromArgb(0, 128, 0));
            int triWidth = Math.Max(6, h / 8);
            int triHeight = Math.Max(6, h / 8);
            float baseY = h - 6f; // Base directly at the lower scale edge
            var triPoints = new[] {
                new PointF(cx - triWidth, baseY),
                new PointF(cx + triWidth, baseY),
                new PointF(cx, baseY - triHeight) // Tip points up
            };
            g.FillPolygon(brushTri, triPoints);
            g.DrawPolygon(penTri, triPoints);
        }
    }
}
