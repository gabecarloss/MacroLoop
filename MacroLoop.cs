// MacroLoop - grava o que voce faz no teclado e/ou no controle e repete em loop.
// A reproducao e sempre pelo teclado (SendInput). O controle e lido via XInput (somente leitura).
// O teclado so e gravado enquanto o jogo configurado esta em foco.
// Nao le nem altera arquivos ou memoria de nenhum jogo.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class MacroLoop {
    [StructLayout(LayoutKind.Sequential)] struct XS { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] struct UNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public UNION u; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; }

    [DllImport("xinput1_4.dll")] static extern int XInputGetState(int i, out XS s);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool PeekMessage(out MSG m, IntPtr h, uint min, uint max, uint remove);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint p);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint p);

    const uint WM_HOTKEY = 0x0312, PM_REMOVE = 1, MOD_NOREPEAT = 0x4000;
    const int HK_REC = 1, HK_PLAY = 2, HK_EXIT = 3;
    const int VK_F8 = 0x77, VK_F9 = 0x78, VK_F10 = 0x79;

    static readonly string[] PadNames = { "DUp","DDown","DLeft","DRight","Start","Back","LS","RS","LB","RB","A","B","X","Y","LT","RT",
                                          "LUp","LDown","LLeft","LRight","RUp","RDown","RLeft","RRight" };
    static readonly ushort[] Bits = { 0x1,0x2,0x4,0x8,0x10,0x20,0x40,0x80,0x100,0x200,0x1000,0x2000,0x4000,0x8000 };

    static string CfgPath, RecPath;
    static string Processo = "";
    static int[] PadKey = new int[24];                    // -1 = sem tecla; senao scan | (ext << 8)
    static Dictionary<string, int> KeyByName = new Dictionary<string, int>();
    static Dictionary<int, string> NameByKey = new Dictionary<int, string>();
    static int[] WatchVk, WatchCode;                      // teclas do teclado observadas na gravacao
    static HashSet<int> Down = new HashSet<int>();        // teclas que o macro esta segurando agora
    static uint PadMask = 0;                              // estado do controle na reproducao
    static HashSet<int> KbSet = new HashSet<int>();       // teclas do teclado na reproducao
    static int Pad = -1; static long LastPadScan = -10000;
    static Stopwatch Clock = Stopwatch.StartNew();

    const string DefaultConfig =
@"# ==================================================================
#  MacroLoop - configuracao
# ==================================================================

# ---------------------------------------------------------------
# 1) JOGO
# ---------------------------------------------------------------
# Nome do processo do jogo (o nome do .exe, sem o "".exe"").
# Mais facil: deixe vazio, abra o MacroLoop, clique no jogo e
# aperte F8. O nome e descoberto e salvo aqui sozinho.

Processo=

# ---------------------------------------------------------------
# 2) CONTROLE  (so para quem grava jogando no controle)
# ---------------------------------------------------------------
# Quem grava no teclado pode ignorar esta parte.
#
# O macro repete tudo pelo TECLADO. Entao, para cada botao do
# controle, escreva a tecla que faz a MESMA acao no jogo
# (veja nas opcoes de controle/teclado do jogo).
# Deixe vazio o que voce nao usa.
#
# Teste: com o MacroLoop aberto e parado, aperte um botao do
# controle e veja na janela em qual tecla ele vai virar.
#
# Nomes de tecla: A-Z, 0-9, Space, Enter, Esc, Tab, Backspace,
#   Ctrl, Shift, Alt, RCtrl, RShift, RAlt, Up, Down, Left, Right,
#   Insert, Delete, Home, End, PageUp, PageDown, F1-F7, F11, F12,
#   Num0-Num9, NumEnter, NumPlus, NumMinus, NumDot, Comma, Period,
#   Slash, Semicolon, Quote, Backslash, LBracket, RBracket, Minus, Equals
# F8, F9 e F10 sao do macro e nao podem ser usadas.

[Botoes]
A=
B=
X=
Y=
LB=
RB=
LT=
RT=
Start=
Back=
LS=
RS=

[Direcional]
DUp=
DDown=
DLeft=
DRight=

[Analogico esquerdo]
LUp=
LDown=
LLeft=
LRight=

[Analogico direito]
RUp=
RDown=
RLeft=
RRight=
";

    // ---------------------------------------------------------------- teclas

    static string Norm(string s) { return new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()); }

    static void Add(int code, params string[] names) {
        if (!NameByKey.ContainsKey(code)) NameByKey[code] = names[0];
        foreach (var n in names) KeyByName[Norm(n)] = code;
    }

    static void BuildKeys() {
        string row1 = "QWERTYUIOP", row2 = "ASDFGHJKL", row3 = "ZXCVBNM";
        for (int i = 0; i < row1.Length; i++) Add(0x10 + i, row1[i].ToString());
        for (int i = 0; i < row2.Length; i++) Add(0x1E + i, row2[i].ToString());
        for (int i = 0; i < row3.Length; i++) Add(0x2C + i, row3[i].ToString());
        for (int i = 1; i <= 9; i++) Add(0x01 + i, i.ToString());
        Add(0x0B, "0");
        Add(0x01, "Esc", "Escape", "Esq");
        Add(0x0C, "Minus"); Add(0x0D, "Equals"); Add(0x0E, "Backspace"); Add(0x0F, "Tab");
        Add(0x1C, "Enter", "Return");
        Add(0x1D, "Ctrl", "LCtrl", "Control", "LeftCtrl");
        Add(0x2A, "Shift", "LShift", "LeftShift"); Add(0x36, "RShift", "RightShift");
        Add(0x38, "Alt", "LAlt", "LeftAlt");
        Add(0x39, "Space", "Spacebar", "Espaco"); Add(0x3A, "CapsLock");
        Add(0x33, "Comma"); Add(0x34, "Period"); Add(0x35, "Slash"); Add(0x27, "Semicolon"); Add(0x28, "Quote");
        Add(0x2B, "Backslash"); Add(0x1A, "LBracket"); Add(0x1B, "RBracket"); Add(0x29, "Grave");
        for (int i = 1; i <= 7; i++) Add(0x3A + i, "F" + i);
        Add(0x57, "F11"); Add(0x58, "F12");
        Add(0x47, "Num7"); Add(0x48, "Num8"); Add(0x49, "Num9"); Add(0x4A, "NumMinus"); Add(0x4B, "Num4"); Add(0x4C, "Num5");
        Add(0x4D, "Num6"); Add(0x4E, "NumPlus"); Add(0x4F, "Num1"); Add(0x50, "Num2"); Add(0x51, "Num3"); Add(0x52, "Num0");
        Add(0x53, "NumDot"); Add(0x37, "NumMultiply");
        const int E = 0x100;
        Add(E | 0x1D, "RCtrl", "RightCtrl"); Add(E | 0x38, "RAlt", "RightAlt", "AltGr"); Add(E | 0x1C, "NumEnter"); Add(E | 0x35, "NumDivide");
        Add(E | 0x48, "Up", "UpArrow", "ArrowUp", "SetaCima", "SetaParaCima");
        Add(E | 0x50, "Down", "DownArrow", "ArrowDown", "SetaBaixo", "SetaParaBaixo");
        Add(E | 0x4B, "Left", "LeftArrow", "ArrowLeft", "SetaEsquerda");
        Add(E | 0x4D, "Right", "RightArrow", "ArrowRight", "SetaDireita");
        Add(E | 0x52, "Insert"); Add(E | 0x53, "Delete"); Add(E | 0x47, "Home"); Add(E | 0x4F, "End");
        Add(E | 0x49, "PageUp"); Add(E | 0x51, "PageDown");
    }

    static bool IsExtendedVk(int vk) {
        return (vk >= 0x21 && vk <= 0x28) || vk == 0x2D || vk == 0x2E || vk == 0x6F || vk == 0xA3 || vk == 0xA5;
    }

    static void BuildWatch() {
        var vks = new List<int>(); var codes = new List<int>();
        for (int vk = 0x08; vk <= 0xFE; vk++) {
            if (vk == 0x10 || vk == 0x11 || vk == 0x12) continue;      // Shift/Ctrl/Alt genericos (usa-se os lados)
            if (vk == 0x5B || vk == 0x5C || vk == 0x5D) continue;      // teclas Windows / menu
            if (vk == VK_F8 || vk == VK_F9 || vk == VK_F10) continue;  // teclas do macro
            if (vk >= 0xA6 && vk <= 0xB7) continue;                    // navegador / midia
            uint sc = MapVirtualKey((uint)vk, 0);
            if (sc == 0 || sc > 0x7F) continue;
            vks.Add(vk); codes.Add((int)sc | (IsExtendedVk(vk) ? 0x100 : 0));
        }
        WatchVk = vks.ToArray(); WatchCode = codes.ToArray();
    }

    static string KeyLabel(int code) { string n; return NameByKey.TryGetValue(code, out n) ? n : ("0x" + code.ToString("X3")); }

    // ---------------------------------------------------------------- config

    static string ReadText(string path, out Encoding enc) {
        byte[] b = File.ReadAllBytes(path);
        try { enc = new UTF8Encoding(false, true); return enc.GetString(b).TrimStart('﻿'); }
        catch (DecoderFallbackException) { enc = Encoding.Default; return enc.GetString(b); }
    }

    static void EnsureConfig() {
        if (!File.Exists(CfgPath)) {
            File.WriteAllText(CfgPath, DefaultConfig.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(false));
            Say("config.ini criado. Abra ele no Bloco de Notas se for gravar no controle.");
        }
    }

    static List<string> LoadConfig() {
        var errors = new List<string>();
        Processo = ""; for (int i = 0; i < 24; i++) PadKey[i] = -1;
        LastPid = 0;
        Encoding enc;
        foreach (var raw in ReadText(CfgPath, out enc).Split('\n')) {
            var line = raw;
            int c = line.IndexOf('#'); if (c >= 0) line = line.Substring(0, c);
            line = line.Trim();
            if (line.Length == 0 || line.StartsWith("[") || line.StartsWith(";")) continue;
            int eq = line.IndexOf('=');
            if (eq < 0) { errors.Add("Linha invalida: " + line); continue; }
            string name = line.Substring(0, eq).Trim(), val = line.Substring(eq + 1).Trim();
            if (name.Equals("Processo", StringComparison.OrdinalIgnoreCase)) {
                if (val.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) val = val.Substring(0, val.Length - 4);
                Processo = val; continue;
            }
            int idx = Array.FindIndex(PadNames, n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) { errors.Add("Botao desconhecido: " + name); continue; }
            if (val.Length == 0) continue;
            int code;
            if (!KeyByName.TryGetValue(Norm(val), out code)) { errors.Add("Tecla desconhecida em " + name + ": " + val); continue; }
            PadKey[idx] = code;
        }
        return errors;
    }

    static void SaveProcesso(string name) {
        Encoding enc;
        var lines = ReadText(CfgPath, out enc).Replace("\r\n", "\n").Split('\n').ToList();
        int i = lines.FindIndex(l => l.TrimStart().StartsWith("Processo", StringComparison.OrdinalIgnoreCase) && l.Contains("="));
        if (i >= 0) lines[i] = "Processo=" + name; else lines.Insert(0, "Processo=" + name);
        File.WriteAllText(CfgPath, string.Join("\r\n", lines), enc is UTF8Encoding ? new UTF8Encoding(false) : enc);
        Processo = name; LastPid = 0;
    }

    static void ShowStatus() {
        foreach (var e in LoadConfig()) Say("AVISO no config.ini: " + e);
        Say("Jogo: " + (Processo.Length > 0 ? Processo : "nao definido  ->  clique no jogo e aperte F8"));
        ReadPad();
        Say("Controle: " + (Pad >= 0 ? "conectado" : "nao conectado (so precisa se for gravar no controle)"));
        Say("Botoes do controle com tecla no config.ini: " + PadKey.Count(k => k >= 0) + " de 24");
    }

    // ---------------------------------------------------------------- entrada

    static uint Digit(XS s) {
        uint m = 0;
        for (int i = 0; i < 14; i++) if ((s.Buttons & Bits[i]) != 0) m |= 1u << i;
        if (s.LT > 64) m |= 1u << 14;
        if (s.RT > 64) m |= 1u << 15;
        const int T = 16000; // ~metade do curso do analogico
        if (s.LY > T) m |= 1u << 16; if (s.LY < -T) m |= 1u << 17; if (s.LX < -T) m |= 1u << 18; if (s.LX > T) m |= 1u << 19;
        if (s.RY > T) m |= 1u << 20; if (s.RY < -T) m |= 1u << 21; if (s.RX < -T) m |= 1u << 22; if (s.RX > T) m |= 1u << 23;
        return m;
    }

    static uint ReadPad() {
        XS s;
        if (Pad >= 0) { if (XInputGetState(Pad, out s) == 0) return Digit(s); Pad = -1; Say("Controle desconectado."); }
        long now = Clock.ElapsedMilliseconds;
        if (now - LastPadScan < 1000) return 0; // procurar controle desconectado e lento: so 1x por segundo
        LastPadScan = now;
        for (int i = 0; i < 4; i++) if (XInputGetState(i, out s) == 0) { Pad = i; return Digit(s); }
        return 0;
    }

    static bool IsDown(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

    static uint LastPid = 0; static bool LastFocus = false;
    static bool GameFocused() {
        if (Processo.Length == 0) return false;
        uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        if (pid == LastPid) return LastFocus;
        LastPid = pid;
        try { LastFocus = Process.GetProcessById((int)pid).ProcessName.Equals(Processo, StringComparison.OrdinalIgnoreCase); } catch { LastFocus = false; }
        return LastFocus;
    }

    static string ForegroundProcess() {
        uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        if (pid == 0 || pid == (uint)Process.GetCurrentProcess().Id) return null;
        try { var n = Process.GetProcessById((int)pid).ProcessName; return n.Equals("explorer", StringComparison.OrdinalIgnoreCase) ? null : n; } catch { return null; }
    }

    // ---------------------------------------------------------------- saida

    static void SendKey(int code, bool down) {
        var inp = new INPUT[1];
        inp[0].type = 1;
        inp[0].u.ki.wScan = (ushort)(code & 0xFF);
        inp[0].u.ki.dwFlags = 0x8u | (down ? 0u : 0x2u) | ((code & 0x100) != 0 ? 0x1u : 0u);
        SendInput(1, inp, Marshal.SizeOf(typeof(INPUT)));
    }

    // Tecla apertada = tecla gravada do teclado OU botao do controle ligado a ela.
    static void Recompute() {
        var want = new HashSet<int>(KbSet);
        for (int i = 0; i < 24; i++) if ((PadMask & (1u << i)) != 0 && PadKey[i] >= 0) want.Add(PadKey[i]);
        foreach (var k in Down.Where(k => !want.Contains(k)).ToList()) { SendKey(k, false); Down.Remove(k); }
        foreach (var k in want.Where(k => !Down.Contains(k)).ToList()) { SendKey(k, true); Down.Add(k); }
    }
    static void ReleaseAll() { foreach (var k in Down) SendKey(k, false); Down.Clear(); }

    // ---------------------------------------------------------------- gravacao

    struct Ev { public long T; public bool Pad; public uint Val; public bool Dn; }

    static void Save(List<Ev> evs, long end) {
        var sb = new StringBuilder();
        sb.AppendLine("# MacroLoop. Linhas: tempo_ms P estado_do_controle | tempo_ms K codigo_da_tecla D/U");
        foreach (var e in evs) sb.AppendLine(e.Pad ? (e.T + " P " + e.Val) : (e.T + " K " + e.Val + " " + (e.Dn ? "D" : "U")));
        sb.AppendLine("END " + end);
        File.WriteAllText(RecPath, sb.ToString());
    }

    static bool Load(out Ev[] evs, out long end) {
        evs = null; end = 0;
        if (!File.Exists(RecPath)) return false;
        var l = new List<Ev>();
        foreach (var raw in File.ReadAllLines(RecPath)) {
            var p = raw.Trim().Split(' ');
            if (p.Length < 2 || p[0].StartsWith("#")) continue;
            long t; uint v;
            if (p[0] == "END") { long.TryParse(p[1], out end); continue; }
            if (!long.TryParse(p[0], out t)) continue;
            if (p.Length == 2 && uint.TryParse(p[1], out v)) l.Add(new Ev { T = t, Pad = true, Val = v });            // formato antigo
            else if (p.Length == 3 && p[1] == "P" && uint.TryParse(p[2], out v)) l.Add(new Ev { T = t, Pad = true, Val = v });
            else if (p.Length == 4 && p[1] == "K" && uint.TryParse(p[2], out v)) l.Add(new Ev { T = t, Pad = false, Val = v, Dn = p[3] == "D" });
        }
        evs = l.ToArray();
        return evs.Length > 0 && end > 0;
    }

    static void WarnUnmapped(IEnumerable<Ev> evs) {
        uint used = 0; foreach (var e in evs) if (e.Pad) used |= e.Val;
        var miss = Enumerable.Range(0, 24).Where(i => (used & (1u << i)) != 0 && PadKey[i] < 0).Select(i => PadNames[i]).ToList();
        if (miss.Count > 0) Say("AVISO: voce usou botoes do controle sem tecla no config.ini: " + string.Join(", ", miss) + ". Eles nao vao ser repetidos.");
    }

    // ---------------------------------------------------------------- principal

    static void Say(string s) { Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + s); }
    static void Beep(int f, int n) { for (int i = 0; i < n; i++) Console.Beep(f, 120); }

    public static int Main(string[] args) {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        CfgPath = Path.Combine(dir, "config.ini"); RecPath = Path.Combine(dir, "gravacao.txt");
        Console.Title = "MacroLoop";
        BuildKeys(); BuildWatch();
        EnsureConfig();
        if (args.Contains("-teste")) { ShowStatus(); Console.WriteLine("INPUT=" + Marshal.SizeOf(typeof(INPUT)) + " teclas_observadas=" + WatchVk.Length); return 0; }

        Console.WriteLine();
        Console.WriteLine("  MacroLoop - grava o que voce faz (teclado e/ou controle) e repete em loop");
        Console.WriteLine();
        Console.WriteLine("  F8  = comecar / parar GRAVACAO   (bipe agudo = gravando, bipe grave = salvo)");
        Console.WriteLine("  F9  = LIGAR / DESLIGAR o loop     (2 bipes = ligado, 1 bipe grave = desligado)");
        Console.WriteLine("  F10 = fechar");
        Console.WriteLine();
        ShowStatus();
        bool ok = RegisterHotKey(IntPtr.Zero, HK_REC, MOD_NOREPEAT, VK_F8);
        ok &= RegisterHotKey(IntPtr.Zero, HK_PLAY, MOD_NOREPEAT, VK_F9);
        ok &= RegisterHotKey(IntPtr.Zero, HK_EXIT, MOD_NOREPEAT, VK_F10);
        if (!ok) Say("AVISO: F8/F9/F10 ja estao em uso por outro programa. Feche-o e abra o MacroLoop de novo.");
        Console.WriteLine();

        timeBeginPeriod(1);
        try {
            int mode = 0; // 0 parado, 1 gravando, 2 repetindo
            var rec = new List<Ev>(); var held = new bool[256]; uint recPad = 0; long recStart = 0;
            Ev[] pe = null; long pEnd = 0; int pi = 0; long pClock = 0, lastTick = 0; int loops = 0; bool paused = false;
            uint idlePad = 0; int lastPadSlot = Pad;
            bool running = true;
            while (running) {
                long now = Clock.ElapsedMilliseconds;
                MSG msg;
                while (running && PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_REMOVE)) {
                    if (msg.message != WM_HOTKEY) continue;
                    int id = msg.wParam.ToInt32();
                    if (id == HK_EXIT) { running = false; break; }

                    if (id == HK_REC) {
                        if (mode == 2) { Say("Desligue o loop (F9) antes de gravar."); continue; }
                        if (mode == 1) {
                            long end = now - recStart;
                            for (int i = 0; i < WatchVk.Length; i++) if (held[WatchVk[i]]) { rec.Add(new Ev { T = end, Val = (uint)WatchCode[i], Dn = false }); held[WatchVk[i]] = false; }
                            if (recPad != 0) rec.Add(new Ev { T = end, Pad = true, Val = 0 });
                            mode = 0;
                            int nk = rec.Count(e => !e.Pad), np = rec.Count(e => e.Pad && e.T > 0);
                            if (nk + np == 0) { Say("Nada foi gravado (o jogo estava em foco?). Gravacao descartada."); Beep(300, 1); continue; }
                            Save(rec, end);
                            Say(string.Format("Gravacao salva: {0:N1} s  |  teclado: {1} eventos  |  controle: {2} eventos", end / 1000.0, nk, np));
                            WarnUnmapped(rec);
                            Say("Aperte F9 para repetir em loop.");
                            Beep(500, 1);
                            continue;
                        }
                        LoadConfig();
                        if (Processo.Length == 0) {
                            var fg = ForegroundProcess();
                            if (fg == null) { Say("Clique na janela do jogo e aperte F8 de novo para eu descobrir qual e o jogo."); Beep(300, 1); continue; }
                            SaveProcesso(fg);
                            Say("Jogo definido: " + fg + " (salvo no config.ini). Aperte F8 de novo para comecar a gravar.");
                            Beep(800, 1);
                            continue;
                        }
                        mode = 1; rec.Clear(); Array.Clear(held, 0, held.Length); recStart = now;
                        recPad = ReadPad(); rec.Add(new Ev { T = 0, Pad = true, Val = recPad });
                        Say("GRAVANDO... jogue normalmente (teclado e/ou controle). F8 para parar.");
                        Beep(1200, 1);
                    }

                    if (id == HK_PLAY) {
                        if (mode == 1) { Say("Pare a gravacao (F8) antes de ligar o loop."); continue; }
                        if (mode == 2) { mode = 0; PadMask = 0; KbSet.Clear(); ReleaseAll(); Say("Loop desligado apos " + loops + " ciclos completos."); Beep(500, 1); continue; }
                        foreach (var e in LoadConfig()) Say("AVISO no config.ini: " + e);
                        if (Processo.Length == 0) { Say("Jogo nao definido: clique no jogo e aperte F8."); Beep(300, 1); continue; }
                        if (!Load(out pe, out pEnd)) { Say("Nenhuma gravacao ainda. Grave com F8 primeiro."); Beep(300, 1); continue; }
                        WarnUnmapped(pe);
                        mode = 2; pi = 0; pClock = 0; lastTick = now; loops = 0; paused = false; PadMask = 0; KbSet.Clear();
                        Say(string.Format("LOOP LIGADO ({0:N1} s por ciclo). Solte o teclado/controle. F9 para desligar.", pEnd / 1000.0));
                        Beep(1000, 2);
                    }
                }
                if (!running) break;

                if (mode == 0) {
                    // Teste do controle: mostra em qual tecla cada botao vai virar.
                    uint m = ReadPad();
                    if (Pad != lastPadSlot) { if (Pad >= 0) Say("Controle conectado."); lastPadSlot = Pad; }
                    uint pressed = m & ~idlePad; idlePad = m;
                    for (int i = 0; i < 24; i++) if ((pressed & (1u << i)) != 0)
                        Say("Controle: " + PadNames[i] + "  ->  " + (PadKey[i] >= 0 ? KeyLabel(PadKey[i]) : "(sem tecla no config.ini)"));
                } else if (mode == 1) {
                    long t = now - recStart;
                    uint m = ReadPad();
                    if (m != recPad) { rec.Add(new Ev { T = t, Pad = true, Val = m }); recPad = m; }
                    bool focus = GameFocused();
                    for (int i = 0; i < WatchVk.Length; i++) {
                        int vk = WatchVk[i];
                        bool d = focus && IsDown(vk); // fora do jogo o teclado nao e gravado
                        if (d != held[vk]) { rec.Add(new Ev { T = t, Val = (uint)WatchCode[i], Dn = d }); held[vk] = d; }
                    }
                } else {
                    long dt = now - lastTick; lastTick = now;
                    if (!GameFocused()) {
                        if (!paused) { ReleaseAll(); paused = true; Say("Pausado: o jogo saiu do foco. Clique no jogo para continuar."); }
                    } else {
                        if (paused) { paused = false; Say("Continuando."); Recompute(); }
                        pClock += dt;
                        bool changed = false;
                        while (pi < pe.Length && pe[pi].T <= pClock) {
                            var e = pe[pi++];
                            if (e.Pad) PadMask = e.Val; else if (e.Dn) KbSet.Add((int)e.Val); else KbSet.Remove((int)e.Val);
                            changed = true;
                        }
                        if (changed) Recompute();
                        if (pClock >= pEnd) { PadMask = 0; KbSet.Clear(); Recompute(); loops++; Say("Ciclo " + loops + " concluido."); pi = 0; pClock = 0; }
                    }
                }
                Thread.Sleep(2);
            }
        } finally {
            ReleaseAll(); timeEndPeriod(1);
            UnregisterHotKey(IntPtr.Zero, HK_REC); UnregisterHotKey(IntPtr.Zero, HK_PLAY); UnregisterHotKey(IntPtr.Zero, HK_EXIT);
            Say("Fechado.");
        }
        return 0;
    }
}
