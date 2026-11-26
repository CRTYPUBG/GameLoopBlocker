using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GameLoopBlocker
{
    public class MainForm : Form
    {
        private readonly Label _status = new Label();
        private readonly Button _block = new Button();
        private readonly Button _revert = new Button();
        private readonly Button _wipe = new Button();
        private readonly TextBox _logBox = new TextBox();

        public MainForm()
        {
            Text = "By CRTY & RAMBO | GameLoop Güncelleme Engelleyici v2";
            ClientSize = new Size(480, 340);
            MinimumSize = new Size(420, 320);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10f);
            AutoScaleMode = AutoScaleMode.Dpi;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _status.SetBounds(16, 14, 448, 28);
            _status.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            _status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            _block.Text = "Güncellemeyi Engelle";
            _block.SetBounds(16, 52, 148, 44);
            _block.Click += async (s, e) => await Execute(log => new Blocker(log).Apply());

            _revert.Text = "Geri Al";
            _revert.SetBounds(172, 52, 148, 44);
            _revert.Click += async (s, e) => await Execute(log => new Blocker(log).Revert());

            _wipe.Text = "Tam Sil";
            _wipe.SetBounds(328, 52, 136, 44);
            _wipe.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _wipe.Click += async (s, e) =>
            {
                var ok = MessageBox.Show(
                    "GameLoop ve Tencent kalıntıları (klasör, registry, servis, sürücü) tamamen silinecek.\n" +
                    "Tencent'in diğer programlarının kayıtları da silinir.\n\nDevam edilsin mi?",
                    "Tam Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (ok == DialogResult.Yes) await Execute(log => new Uninstaller(log).Run());
            };

            _logBox.Multiline = true;
            _logBox.ReadOnly = true;
            _logBox.ScrollBars = ScrollBars.Vertical;
            _logBox.SetBounds(16, 108, 448, 216);
            _logBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            Controls.AddRange(new Control[] { _status, _block, _revert, _wipe, _logBox });
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            bool blocked = Blocker.IsBlocked();
            _status.Text = blocked ? "Durum: Engelli" : "Durum: Engel yok";
            _status.ForeColor = blocked ? Color.SeaGreen : Color.DimGray;
        }

        private void Append(string msg, LogLevel level)
        {
            string prefix = level == LogLevel.Ok ? "[OK] " : level == LogLevel.Warn ? "[!] " : "";
            _logBox.AppendText(prefix + msg + Environment.NewLine);
        }

        private async Task Execute(Action<Action<string, LogLevel>> work)
        {
            SetButtons(false);
            _logBox.Clear();

            // İşlem arka plan thread'inde çalışır; log çağrıları UI thread'ine geri taşınır.
            Action<string, LogLevel> log = (msg, lvl) => BeginInvoke(new Action(() => Append(msg, lvl)));
            try
            {
                await Task.Run(() => work(log));
            }
            catch (Exception ex)
            {
                Append("HATA: " + ex.Message, LogLevel.Warn);
            }

            RefreshStatus();
            SetButtons(true);
        }

        private void SetButtons(bool enabled)
        {
            _block.Enabled = _revert.Enabled = _wipe.Enabled = enabled;
        }
    }
}
