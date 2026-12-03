using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LimpadorPC
{
    internal enum Acao { Pasta, Dns, Lixeira }

    internal sealed class Alvo
    {
        public string Nome;
        public string Detalhe;
        public string[] Caminhos;
        public Acao Tipo;
        public bool Admin;
        public bool Recomendado;
        public long Tamanho;
        public int Ficheiros;
    }

    internal static class Nativo
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern int SHEmptyRecycleBin(IntPtr janela, string raiz, uint flags);
    }

    internal static class Limpeza
    {
        public static long Medir(string raiz, long[] acc)
        {
            long total = 0;
            if (string.IsNullOrEmpty(raiz) || !Directory.Exists(raiz)) return 0;

            var pilha = new Stack<string>();
            pilha.Push(raiz);
            while (pilha.Count > 0)
            {
                string pasta = pilha.Pop();
                try
                {
                    foreach (string f in Directory.GetFiles(pasta))
                    {
                        try { total += new FileInfo(f).Length; acc[1] = acc[1] + 1; }
                        catch { }
                    }
                }
                catch { }
                try
                {
                    foreach (string sub in Directory.GetDirectories(pasta)) pilha.Push(sub);
                }
                catch { }
            }
            return total;
        }

        public static void Apagar(string raiz, long[] acc)
        {
            if (string.IsNullOrEmpty(raiz) || !Directory.Exists(raiz)) return;

            var pilha = new Stack<string>();
            pilha.Push(raiz);
            while (pilha.Count > 0)
            {
                string pasta = pilha.Pop();
                try
                {
                    foreach (string f in Directory.GetFiles(pasta))
                    {
                        try
                        {
                            long t = new FileInfo(f).Length;
                            File.SetAttributes(f, FileAttributes.Normal);
                            File.Delete(f);
                            acc[0] = acc[0] + t;
                            acc[1] = acc[1] + 1;
                        }
                        catch { }
                    }
                }
                catch { }
                try
                {
                    foreach (string sub in Directory.GetDirectories(pasta)) pilha.Push(sub);
                }
                catch { }
            }
            RemoverVazias(raiz, raiz);
        }

        private static void RemoverVazias(string pasta, string raiz)
        {
            try
            {
                foreach (string sub in Directory.GetDirectories(pasta)) RemoverVazias(sub, raiz);
            }
            catch { }
            try
            {
                if (string.Equals(pasta, raiz, StringComparison.OrdinalIgnoreCase)) return;
                if (Directory.GetFileSystemEntries(pasta).Length == 0) Directory.Delete(pasta, false);
            }
            catch { }
        }

        public static List<string> Expandir(string[] padroes)
        {
            var res = new List<string>();
            if (padroes == null) return res;

            foreach (string original in padroes)
            {
                if (string.IsNullOrEmpty(original)) continue;
                string[] partes = original.Split('*');
                if (partes.Length == 1)
                {
                    if (Directory.Exists(original)) res.Add(original);
                    continue;
                }
                string prefixo = partes[0].TrimEnd('\\');
                string resto = partes[1].TrimStart('\\');
                try
                {
                    if (!Directory.Exists(prefixo)) continue;
                    foreach (string pasta in Directory.GetDirectories(prefixo))
                    {
                        string candidato = resto.Length == 0 ? pasta : Path.Combine(pasta, resto);
                        if (Directory.Exists(candidato)) res.Add(candidato);
                    }
                }
                catch { }
            }
            return res;
        }
    }

    internal sealed class Janela : Form
    {
        private readonly List<Alvo> alvos = new List<Alvo>();
        private readonly StringBuilder registo = new StringBuilder();
        private ListView lista;
        private ProgressBar progresso;
        private Label estado;
        private Button btnAnalisar;
        private Button btnLimpar;
        private Button btnAdmin;
        private bool ocupado;
        private string ultimoRegisto = "";

        public Janela()
        {
            Text = "Limpador de PC";
            ClientSize = new Size(900, 660);
            MinimumSize = new Size(780, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(17, 21, 27);
            ForeColor = Color.FromArgb(230, 237, 243);
            Font = new Font("Segoe UI", 9F);

            ConstruirAlvos();
            ConstruirUi();
            CarregarLista();
            MarcarRecomendados();
        }

        // ------------------------------------------------------------------ dados

        private void ConstruirAlvos()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string progdata = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

            Add("Ficheiros temporários do utilizador", @"%LOCALAPPDATA%\Temp", Acao.Pasta, false, true,
                @"%LOCALAPPDATA%\Temp");

            Add("Ficheiros temporários do Windows", @"%WINDIR%\Temp", Acao.Pasta, true, true,
                @"%WINDIR%\Temp");

            Add("Cache de internet (INetCache)", @"%LOCALAPPDATA%\Microsoft\Windows\INetCache", Acao.Pasta, false, true,
                @"%LOCALAPPDATA%\Microsoft\Windows\INetCache");

            Add("Cache dos navegadores", "Edge, Chrome, Brave, Opera — todas as contas", Acao.Pasta, false, true,
                Path.Combine(local, @"Microsoft\Edge\User Data\*\Cache"),
                Path.Combine(local, @"Microsoft\Edge\User Data\*\Code Cache"),
                Path.Combine(local, @"Microsoft\Edge\User Data\*\GPUCache"),
                Path.Combine(local, @"Google\Chrome\User Data\*\Cache"),
                Path.Combine(local, @"Google\Chrome\User Data\*\Code Cache"),
                Path.Combine(local, @"Google\Chrome\User Data\*\GPUCache"),
                Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data\*\Cache"),
                Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data\*\Code Cache"),
                Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data\*\GPUCache"),
                Path.Combine(local, @"Opera Software\Opera Stable\Cache"),
                Path.Combine(local, @"Opera Software\Opera Stable\Code Cache"),
                Path.Combine(local, @"Opera Software\Opera Stable\GPUCache"));

            Add("Relatórios de falhas (WER)", @"CrashDumps e Windows Error Reporting", Acao.Pasta, true, true,
                @"%LOCALAPPDATA%\CrashDumps",
                Path.Combine(progdata, @"Microsoft\Windows\WER\ReportQueue"),
                Path.Combine(progdata, @"Microsoft\Windows\WER\ReportArchive"));

            Add("Cache do Windows Update", @"%WINDIR%\SoftwareDistribution\Download", Acao.Pasta, true, false,
                Path.Combine(win, @"SoftwareDistribution\Download"));

            Add("Prefetch", @"%WINDIR%\Prefetch (arranque pode ficar mais lento na 1.ª vez)", Acao.Pasta, true, false,
                Path.Combine(win, "Prefetch"));

            Add("Registos do sistema (CBS / DISM)", @"%WINDIR%\Logs\CBS e \DISM", Acao.Pasta, true, false,
                Path.Combine(win, @"Logs\CBS"),
                Path.Combine(win, @"Logs\DISM"));

            Add("Reciclagem", "Esvazia a lixeira de todos os discos", Acao.Lixeira, false, true);

            Add("Cache DNS", "ipconfig /flushdns", Acao.Dns, false, true);
        }

        private void Add(string nome, string detalhe, Acao tipo, bool admin, bool recomendado, params string[] caminhos)
        {
            var a = new Alvo();
            a.Nome = nome;
            a.Detalhe = detalhe;
            a.Tipo = tipo;
            a.Admin = admin;
            a.Recomendado = recomendado;

            var resolvidos = new List<string>();
            if (caminhos != null)
            {
                foreach (string c in caminhos)
                    resolvidos.Add(Environment.ExpandEnvironmentVariables(c));
            }
            a.Caminhos = resolvidos.ToArray();
            alvos.Add(a);
        }

        // ------------------------------------------------------------------ interface

        private void ConstruirUi()
        {
            var raiz = new TableLayoutPanel();
            raiz.Dock = DockStyle.Fill;
            raiz.ColumnCount = 1;
            raiz.RowCount = 3;
            raiz.Padding = new Padding(18, 16, 18, 14);
            raiz.BackColor = BackColor;
            raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(raiz);

            // cabeçalho
            var cabecalho = new FlowLayoutPanel();
            cabecalho.FlowDirection = FlowDirection.TopDown;
            cabecalho.WrapContents = false;
            cabecalho.AutoSize = true;
            cabecalho.Dock = DockStyle.Fill;
            cabecalho.Margin = new Padding(0, 0, 0, 12);

            var titulo = new Label();
            titulo.Text = "Limpador de PC";
            titulo.AutoSize = true;
            titulo.ForeColor = Color.White;
            titulo.Font = new Font("Segoe UI Semibold", 19F);
            titulo.Margin = new Padding(0);

            var subtitulo = new Label();
            subtitulo.Text = "Remove temporários, caches e lixo do sistema. Nada fora das categorias listadas é tocado.";
            subtitulo.AutoSize = true;
            subtitulo.ForeColor = Color.FromArgb(148, 163, 184);
            subtitulo.Margin = new Padding(2, 4, 0, 0);

            cabecalho.Controls.Add(titulo);
            cabecalho.Controls.Add(subtitulo);

            if (!EhAdmin())
            {
                var aviso = new Label();
                aviso.Text = "Modo normal: as categorias que exigem administrador aparecem a cinzento.";
                aviso.AutoSize = true;
                aviso.ForeColor = Color.FromArgb(251, 191, 36);
                aviso.Margin = new Padding(2, 8, 0, 0);
                cabecalho.Controls.Add(aviso);
            }
            raiz.Controls.Add(cabecalho, 0, 0);

            // lista
            lista = new ListView();
            lista.View = View.Details;
            lista.CheckBoxes = true;
            lista.FullRowSelect = true;
            lista.MultiSelect = false;
            lista.HideSelection = false;
            lista.Dock = DockStyle.Fill;
            lista.BorderStyle = BorderStyle.None;
            lista.BackColor = Color.FromArgb(24, 29, 37);
            lista.ForeColor = Color.FromArgb(230, 237, 243);
            lista.Margin = new Padding(0);
            lista.Columns.Add("Categoria", 270);
            lista.Columns.Add("O que é limpo", 430);
            lista.Columns.Add("Tamanho", 130, HorizontalAlignment.Right);
            lista.ItemCheck += delegate { AgendarResumo(); };
            lista.DoubleClick += delegate { Analisar(); };
            raiz.Controls.Add(lista, 0, 1);

            // rodapé
            var pe = new TableLayoutPanel();
            pe.ColumnCount = 1;
            pe.RowCount = 3;
            pe.AutoSize = true;
            pe.Dock = DockStyle.Fill;
            pe.Margin = new Padding(0, 12, 0, 0);
            pe.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            pe.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            pe.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            progresso = new ProgressBar();
            progresso.Dock = DockStyle.Top;
            progresso.Height = 6;
            progresso.Maximum = 100;
            progresso.Margin = new Padding(0, 0, 0, 8);
            pe.Controls.Add(progresso, 0, 0);

            estado = new Label();
            estado.Text = "Escolhe as categorias e carrega em Analisar.";
            estado.AutoSize = true;
            estado.ForeColor = Color.FromArgb(148, 163, 184);
            estado.Margin = new Padding(2, 2, 0, 10);
            pe.Controls.Add(estado, 0, 1);

            var botoes = new FlowLayoutPanel();
            botoes.FlowDirection = FlowDirection.LeftToRight;
            botoes.WrapContents = false;
            botoes.AutoSize = true;
            botoes.Dock = DockStyle.Fill;
            botoes.Margin = new Padding(0);

            btnAnalisar = Botao("Analisar", Color.FromArgb(42, 50, 61), Color.FromArgb(230, 237, 243));
            btnAnalisar.Click += delegate { Analisar(); };

            btnLimpar = Botao("Limpar selecionados", Color.FromArgb(22, 163, 74), Color.White);
            btnLimpar.Click += delegate { Limpar(); };

            var btnRegistos = Botao("Abrir registos", Color.FromArgb(42, 50, 61), Color.FromArgb(230, 237, 243));
            btnRegistos.Click += delegate { AbrirRegistos(); };

            btnAdmin = Botao("Reiniciar como administrador", Color.FromArgb(42, 50, 61), Color.FromArgb(230, 237, 243));
            btnAdmin.Click += delegate { ReiniciarComoAdmin(); };
            btnAdmin.Visible = !EhAdmin();

            var btnSair = Botao("Sair", Color.FromArgb(42, 50, 61), Color.FromArgb(230, 237, 243));
            btnSair.Click += delegate { Close(); };

            botoes.Controls.Add(btnAnalisar);
            botoes.Controls.Add(btnLimpar);
            botoes.Controls.Add(btnRegistos);
            botoes.Controls.Add(btnAdmin);
            botoes.Controls.Add(btnSair);
            pe.Controls.Add(botoes, 0, 2);

            raiz.Controls.Add(pe, 0, 2);

            AcceptButton = btnLimpar;
        }

        private static Button Botao(string texto, Color fundo, Color frente)
        {
            var b = new Button();
            b.Text = texto;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = fundo;
            b.ForeColor = frente;
            b.AutoSize = true;
            b.Padding = new Padding(16, 9, 16, 9);
            b.Margin = new Padding(0, 0, 8, 0);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.TabStop = false;
            return b;
        }

        private void CarregarLista()
        {
            bool admin = EhAdmin();
            foreach (Alvo a in alvos)
            {
                var item = new ListViewItem(a.Nome);
                item.SubItems.Add(a.Detalhe);
                item.SubItems.Add("—");
                item.Tag = a;
                if (a.Admin && !admin) item.ForeColor = Color.FromArgb(148, 163, 184);
                lista.Items.Add(item);
            }
        }

        private void MarcarRecomendados()
        {
            bool admin = EhAdmin();
            foreach (ListViewItem item in lista.Items)
            {
                var a = (Alvo)item.Tag;
                if (a.Recomendado && (admin || !a.Admin)) item.Checked = true;
            }
            AtualizarResumo();
        }

        private void AgendarResumo()
        {
            if (!IsHandleCreated) return;
            BeginInvoke(new Action(AtualizarResumo));
        }

        private void AtualizarResumo()
        {
            if (ocupado) return;
            long total = 0;
            int n = 0;
            foreach (ListViewItem item in lista.Items)
            {
                if (!item.Checked) continue;
                n++;
                var a = (Alvo)item.Tag;
                if (a.Tamanho > 0) total += a.Tamanho;
            }
            string extra = total > 0 ? " · ~" + Formatado(total) + " recuperáveis" : "";
            estado.Text = string.Format("{0} categoria(s) selecionada(s){1}.", n, extra);
        }

        private void DefinirTexto(Alvo a, string texto)
        {
            foreach (ListViewItem item in lista.Items)
            {
                if (!ReferenceEquals(item.Tag, a)) continue;
                item.SubItems[2].Text = texto;
                return;
            }
        }

        private void AlternarBotoes(bool ativo)
        {
            btnAnalisar.Enabled = ativo;
            btnLimpar.Enabled = ativo;
        }

        // ------------------------------------------------------------------ ações

        private async void Analisar()
        {
            if (ocupado) return;
            ocupado = true;
            AlternarBotoes(false);
            progresso.Maximum = Math.Max(alvos.Count, 1);
            progresso.Value = 0;

            foreach (Alvo a in alvos)
            {
                a.Tamanho = 0;
                a.Ficheiros = 0;
                DefinirTexto(a, "…");
            }

            var copia = new List<Alvo>(alvos);
            try
            {
                for (int i = 0; i < copia.Count; i++)
                {
                    Alvo a = copia[i];
                    estado.Text = "A analisar: " + a.Nome;

                    if (a.Tipo == Acao.Pasta)
                    {
                        List<string> caminhos = Limpeza.Expandir(a.Caminhos);
                        var acc = new long[2];
                        await Task.Run(delegate
                        {
                            foreach (string c in caminhos) acc[0] = acc[0] + Limpeza.Medir(c, acc);
                        });
                        a.Tamanho = acc[0];
                        a.Ficheiros = (int)acc[1];
                        DefinirTexto(a, a.Ficheiros > 0
                            ? Formatado(a.Tamanho) + " · " + a.Ficheiros.ToString(CultureInfo.InvariantCulture)
                            : "vazio");
                    }
                    else
                    {
                        DefinirTexto(a, a.Tipo == Acao.Dns ? "ação" : "—");
                    }

                    progresso.Value = Math.Min(i + 1, progresso.Maximum);
                }
            }
            finally
            {
                ocupado = false;
                AlternarBotoes(true);
                AtualizarResumo();
            }
        }

        private async void Limpar()
        {
            if (ocupado) return;

            var escolhidos = new List<Alvo>();
            foreach (ListViewItem item in lista.Items)
                if (item.Checked) escolhidos.Add((Alvo)item.Tag);

            if (escolhidos.Count == 0)
            {
                MessageBox.Show(this, "Seleciona pelo menos uma categoria.", "Limpador de PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            long previsto = 0;
            foreach (Alvo a in escolhidos) if (a.Tamanho > 0) previsto += a.Tamanho;

            string aviso = string.Format(
                "Vão ser limpas {0} categoria(s){1}.\n\n" +
                "• Ficheiros em uso são ignorados — nada é forçado.\n" +
                "• A reciclagem é esvaziada sem confirmação.\n" +
                "• Programas abertos podem ter de ser reiniciados.\n\nContinuar?",
                escolhidos.Count,
                previsto > 0 ? " (~" + Formatado(previsto) + ")" : "");

            if (MessageBox.Show(this, aviso, "Confirmar limpeza",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            ocupado = true;
            AlternarBotoes(false);
            progresso.Maximum = Math.Max(escolhidos.Count, 1);
            progresso.Value = 0;

            registo.Length = 0;
            registo.AppendLine("Limpador de PC — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            registo.AppendLine("Administrador: " + (EhAdmin() ? "sim" : "não"));
            registo.AppendLine();

            long total = 0;
            int apagados = 0;

            try
            {
                for (int i = 0; i < escolhidos.Count; i++)
                {
                    Alvo a = escolhidos[i];
                    estado.Text = "A limpar: " + a.Nome;
                    var acc = new long[2];

                    if (a.Tipo == Acao.Pasta)
                    {
                        List<string> caminhos = Limpeza.Expandir(a.Caminhos);
                        await Task.Run(delegate
                        {
                            foreach (string c in caminhos) Limpeza.Apagar(c, acc);
                        });
                    }
                    else if (a.Tipo == Acao.Lixeira)
                    {
                        await Task.Run(delegate { Nativo.SHEmptyRecycleBin(IntPtr.Zero, null, 7); });
                    }
                    else
                    {
                        await Task.Run(delegate
                        {
                            try
                            {
                                var psi = new ProcessStartInfo("ipconfig", "/flushdns");
                                psi.UseShellExecute = false;
                                psi.CreateNoWindow = true;
                                psi.WindowStyle = ProcessWindowStyle.Hidden;
                                psi.RedirectStandardOutput = true;
                                psi.RedirectStandardError = true;
                                using (Process p = Process.Start(psi))
                                {
                                    if (p != null) p.WaitForExit(8000);
                                }
                            }
                            catch { }
                        });
                    }

                    total += acc[0];
                    apagados += (int)acc[1];
                    registo.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "  {0}: {1} ficheiro(s), {2}", a.Nome, acc[1], Formatado(acc[0])));
                    DefinirTexto(a, a.Tipo == Acao.Pasta ? "limpo" : "feito");
                    progresso.Value = Math.Min(i + 1, progresso.Maximum);
                }
            }
            finally
            {
                registo.AppendLine();
                registo.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "Total: {0} ficheiro(s), {1} recuperados", apagados, Formatado(total)));
                GravarRegisto(registo.ToString());

                ocupado = false;
                AlternarBotoes(true);
                atualizarDepoisDaLimpeza(apagados, total);
            }
        }

        private void atualizarDepoisDaLimpeza(int apagados, long total)
        {
            estado.Text = string.Format(CultureInfo.InvariantCulture,
                "Limpeza concluída — {0} ficheiro(s), {1} recuperados.", apagados, Formatado(total));

            string onde = string.IsNullOrEmpty(ultimoRegisto) ? "(registo não gravado)" : ultimoRegisto;
            MessageBox.Show(this,
                string.Format(CultureInfo.InvariantCulture,
                    "Limpeza concluída.\n\n{0} ficheiro(s) removidos.\n~{1} recuperados.\n\nRegisto:\n{2}",
                    apagados, Formatado(total), onde),
                "Limpador de PC", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ------------------------------------------------------------------ utilidades

        private void GravarRegisto(string texto)
        {
            try
            {
                string pasta = PastaRegistos();
                Directory.CreateDirectory(pasta);
                string ficheiro = Path.Combine(pasta,
                    "limpeza-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".log");
                File.WriteAllText(ficheiro, texto, new UTF8Encoding(true));
                ultimoRegisto = ficheiro;
            }
            catch { ultimoRegisto = ""; }
        }

        private static string PastaRegistos()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LimpadorPC");
        }

        private void AbrirRegistos()
        {
            try
            {
                string pasta = PastaRegistos();
                Directory.CreateDirectory(pasta);
                Process.Start("explorer.exe", "\"" + pasta + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Limpador de PC",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static bool EhAdmin()
        {
            try
            {
                var identidade = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identidade).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        private void ReiniciarComoAdmin()
        {
            try
            {
                var psi = new ProcessStartInfo(Application.ExecutablePath);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Não foi possível pedir elevação:\n" + ex.Message,
                    "Limpador de PC", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static string Formatado(long bytes)
        {
            if (bytes <= 0) return "0 B";
            string[] unidades = { "B", "KB", "MB", "GB", "TB" };
            double v = bytes;
            int i = 0;
            while (v >= 1024 && i < unidades.Length - 1)
            {
                v /= 1024;
                i++;
            }
            return string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                i == 0 ? "{0:0} {1}" : "{0:0.0} {1}", v, unidades[i]);
        }
    }

    internal static class Programa
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Janela());
        }
    }
}
