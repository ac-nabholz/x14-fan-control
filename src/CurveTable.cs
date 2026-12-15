using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace X14FanControl
{
    /// <summary>Editable table of the fan curve points (keyboard entry), light or dark.</summary>
    public sealed class CurveTable : DataGridView
    {
        private List<CurvePoint> points = new List<CurvePoint>();
        private bool syncing;
        private readonly bool dark;

        public event EventHandler CurveChanged;
        public event EventHandler SelectedIndexChanged;
        public event Action<string> ValidationError;

        public CurveTable(bool dark)
        {
            this.dark = dark;
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            AllowUserToResizeRows = false;
            AllowUserToResizeColumns = false;
            RowHeadersVisible = false;
            SelectionMode = DataGridViewSelectionMode.CellSelect;
            MultiSelect = false;
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            var colT = new DataGridViewTextBoxColumn
            {
                HeaderText = dark ? L.TU("Temp") + " °C" : L.T("Temperature (°C)"),
                ValueType = typeof(int),
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            var colP = new DataGridViewTextBoxColumn
            {
                HeaderText = dark ? L.TU("Fan") + " %" : L.T("Fan") + " (%)",
                ValueType = typeof(int),
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colT.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colP.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            Columns.Add(colT);
            Columns.Add(colP);

            if (dark) ApplyDark();
            else
            {
                BackgroundColor = Palette.Panel;
                BorderStyle = BorderStyle.FixedSingle;
                if (Palette.Dark)
                {
                    // classic layout, dark colours
                    BorderStyle = BorderStyle.None;
                    GridColor = Palette.Border;
                    EnableHeadersVisualStyles = false;
                    ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
                    ColumnHeadersDefaultCellStyle.BackColor = Palette.Field;
                    ColumnHeadersDefaultCellStyle.ForeColor = Palette.Muted;
                    ColumnHeadersDefaultCellStyle.SelectionBackColor = Palette.Field;
                    DefaultCellStyle.BackColor = Palette.Panel;
                    DefaultCellStyle.ForeColor = Palette.Text;
                    DefaultCellStyle.SelectionBackColor = Palette.Hover;
                    DefaultCellStyle.SelectionForeColor = Palette.Text;
                }
            }

            CellValidating += OnCellValidating;
            CellEndEdit += OnCellEndEdit;
            DataError += (s, e) => { e.ThrowException = false; e.Cancel = true; };
            SelectionChanged += delegate
            {
                if (syncing || CurrentCell == null) return;
                EventHandler h = SelectedIndexChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            EditingControlShowing += (s, e) =>
            {
                if (DefaultCellStyle.BackColor.IsEmpty) return;
                e.Control.BackColor = DefaultCellStyle.BackColor;
                e.Control.ForeColor = DefaultCellStyle.ForeColor;
            };
        }

        /// <summary>Dark styling; call again after the accent colour changed.</summary>
        public void ApplyDark()
        {
            if (!dark) return;
            BackgroundColor = G.Panel;
            BorderStyle = BorderStyle.None;
            GridColor = G.Line;
            EnableHeadersVisualStyles = false;
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            ColumnHeadersDefaultCellStyle.BackColor = G.PanelHi;
            ColumnHeadersDefaultCellStyle.ForeColor = G.Muted;
            ColumnHeadersDefaultCellStyle.SelectionBackColor = G.PanelHi;
            ColumnHeadersDefaultCellStyle.Font = G.F("Bahnschrift SemiBold", 8.5f);
            ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            DefaultCellStyle.BackColor = G.Inset;
            DefaultCellStyle.ForeColor = G.Text;
            DefaultCellStyle.SelectionBackColor = G.AccentDeep;
            DefaultCellStyle.SelectionForeColor = G.Accent;
            DefaultCellStyle.Font = G.F("Bahnschrift", 10f);
            Invalidate();
        }

        /// <summary>Colours of the forest layout (dark green, wood and amber).</summary>
        public void ApplyForest()
        {
            if (!dark) return;
            BackgroundColor = Skin.Inset;
            BorderStyle = BorderStyle.None;
            GridColor = Color.FromArgb(40, 62, 38);
            EnableHeadersVisualStyles = false;
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            ColumnHeadersDefaultCellStyle.BackColor = Skin.Drop;
            ColumnHeadersDefaultCellStyle.ForeColor = Skin.Gold;
            ColumnHeadersDefaultCellStyle.SelectionBackColor = Skin.Drop;
            ColumnHeadersDefaultCellStyle.Font = Skin.Serif(9f);
            ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            DefaultCellStyle.BackColor = Skin.Inset;
            DefaultCellStyle.ForeColor = Skin.Text;
            DefaultCellStyle.SelectionBackColor = Color.FromArgb(92, 60, 22);
            DefaultCellStyle.SelectionForeColor = Skin.Gold;
            DefaultCellStyle.Font = Skin.Serif(10f);
            Columns[0].HeaderText = L.T("Temp") + " °C";
            Columns[1].HeaderText = L.T("Fan") + " %";
            Invalidate();
        }

        public List<CurvePoint> Points
        {
            get { return points; }
            set { points = value; RefreshFromPoints(); }
        }

        public int SelectedIndex
        {
            get { return CurrentCell != null ? CurrentCell.RowIndex : -1; }
            set
            {
                if (value < 0 || value >= Rows.Count || IsCurrentCellInEditMode) return;
                if (CurrentCell != null && CurrentCell.RowIndex == value) return;
                syncing = true;
                try { CurrentCell = Rows[value].Cells[CurrentCell != null ? CurrentCell.ColumnIndex : 0]; }
                catch (InvalidOperationException) { }
                finally { syncing = false; }
            }
        }

        public void RefreshFromPoints()
        {
            if (IsCurrentCellInEditMode) return;
            syncing = true;
            try
            {
                int sel = CurrentCell != null ? CurrentCell.RowIndex : -1;
                int col = CurrentCell != null ? CurrentCell.ColumnIndex : 0;
                if (Rows.Count != points.Count)
                {
                    Rows.Clear();
                    foreach (CurvePoint p in points) Rows.Add(p.Temp, p.Pct);
                }
                else
                {
                    for (int i = 0; i < points.Count; i++)
                    {
                        if (!Equals(Rows[i].Cells[0].Value, points[i].Temp)) Rows[i].Cells[0].Value = points[i].Temp;
                        if (!Equals(Rows[i].Cells[1].Value, points[i].Pct)) Rows[i].Cells[1].Value = points[i].Pct;
                    }
                }
                if (sel >= 0 && sel < Rows.Count && (CurrentCell == null || CurrentCell.RowIndex != sel))
                {
                    try { CurrentCell = Rows[sel].Cells[col]; } catch (InvalidOperationException) { }
                }
            }
            finally { syncing = false; }
        }

        private void OnCellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (syncing || !IsCurrentCellInEditMode) return;
            int v;
            string err = null;
            if (!int.TryParse(Convert.ToString(e.FormattedValue).Trim(), out v))
            {
                err = L.T("Please enter a whole number.");
            }
            else if (e.ColumnIndex == 0)
            {
                if (v < FanCurve.MinTemp || v > FanCurve.MaxTemp) err = L.T("Temperature must be between 20 and 100 °C.");
                else
                {
                    for (int i = 0; i < points.Count; i++)
                        if (i != e.RowIndex && points[i].Temp == v) err = L.T("This temperature is already a curve point.");
                }
            }
            else if (v < 0 || v > 100)
            {
                err = L.T("Speed must be between 0 and 100 %.");
            }

            if (err != null)
            {
                e.Cancel = true;
                Rows[e.RowIndex].ErrorText = err;
                Action<string> h = ValidationError;
                if (h != null) h(err);
            }
            else
            {
                Rows[e.RowIndex].ErrorText = "";
            }
        }

        private void OnCellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (syncing) return;
            int row = e.RowIndex;
            if (row < 0 || row >= points.Count) return;
            CurvePoint p = points[row];
            int v;
            try { v = Convert.ToInt32(Rows[row].Cells[e.ColumnIndex].Value); }
            catch { return; }
            if (e.ColumnIndex == 0) p.Temp = v; else p.Pct = v;
            points.Sort((a, b) => a.Temp.CompareTo(b.Temp));
            int idx = points.IndexOf(p);
            BeginInvoke(new Action(delegate
            {
                RefreshFromPoints();
                SelectedIndex = idx;
                EventHandler h = CurveChanged;
                if (h != null) h(this, EventArgs.Empty);
            }));
        }
    }
}
