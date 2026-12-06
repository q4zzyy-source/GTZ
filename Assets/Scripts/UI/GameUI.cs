using System.Collections.Generic;
using UnityEngine;

namespace GTZ
{
    /// <summary>
    /// Весь интерфейс на IMGUI (без префабов и Canvas): загрузка, главное меню, настройки, HUD,
    /// миникарта, карта города, пауза, экраны «заарештовано/загинули». Базовое разрешение 1920x1080.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public static GameUI I;
        const float RefH = 1080f;

        // Палитра: тёплый янтарь заката над Тетеревом + холодный голубой акцент, тёмное «стекло» панелей.
        static readonly Color Pink = new Color(1f, 0.62f, 0.22f);   // основной акцент (янтарь)
        static readonly Color Teal = new Color(0.4f, 0.86f, 1f);    // второй акцент (голубой)
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
        static readonly Color Panel = new Color(0.03f, 0.035f, 0.05f, 0.78f);
        static readonly Color PanelLight = new Color(1f, 1f, 1f, 0.07f);
        public const string Version = "v0.4";

        public bool MapOpen;

        float scale = 1f;
        float VW { get { return Screen.width / scale; } }

        enum Page { Main, Settings, Pause }
        Page page = Page.Main;
        Page settingsBack = Page.Main;
        int sel;
        readonly List<string> items = new List<string>();

        string notifyText;
        float notifyTime = -100f;
        string bigText;
        Color bigColor;
        float bigTime;
        float helpUntil;
        bool helpPinned;

        GUIStyle sTitle, sSub, sItem, sSmall, sMoney, sStreet, sDistrict, sNotify, sBig, sCenter, sValue, sMapLabel;
        bool stylesReady;

        static readonly string[] Tips = {
            "Порада: ручне гальмо (Пробіл) допомагає входити в круті повороти.",
            "Порада: якщо поліція тебе не бачить — зірки блимають. Сховайся і перечекай.",
            "Порада: натисни M, щоб відкрити карту Житомира.",
            "Порада: Михайлівська — пішохідна вулиця. Але хто ж тебе зупинить?",
            "Факт: Сергій Корольов, конструктор ракет, народився в Житомирі.",
            "Порада: поліцейське авто біля відділку можна викрасти. Але чи варто?",
            "Порада: F біля авто з водієм — викинути водія. Свідки можуть викликати поліцію.",
            "Порада: на червоне водії стоять. А ти?",
            "Порада: поліцейські виходять з авто, якщо ти пішки. Бігай швидше за них (Shift).",
        };
        int tipIndex;

        void Awake()
        {
            I = this;
            Tex.Init();
            tipIndex = Random.Range(0, Tips.Length);
        }

        // ------------------------------------------------------------ public API

        public void Notify(string text) { notifyText = text; notifyTime = Time.unscaledTime; }
        public void ShowBigText(string text, Color c) { bigText = text; bigColor = c; bigTime = Time.unscaledTime; }
        public void HideBigText() { bigText = null; }
        public void ShowHelp(float seconds) { helpUntil = Time.unscaledTime + seconds; }
        public void ToggleHelp() { helpPinned = !helpPinned; if (!helpPinned) helpUntil = 0f; }
        public void ResetMenu() { page = Page.Main; sel = 0; MapOpen = false; }
        public void OpenPause() { page = Page.Pause; sel = 0; MapOpen = false; pauseFrame = Time.frameCount; }

        int pauseFrame = -1;
        bool mouseMoved;
        Vector3 lastMouse;

        // ------------------------------------------------------------ input (в Update, чтобы не было двойных срабатываний)

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            if ((Input.mousePosition - lastMouse).sqrMagnitude > 1f) { mouseMoved = true; lastMouse = Input.mousePosition; }
            if (Time.frameCount == pauseFrame) return;
            bool inMenu = gm.State == GameState.MainMenu || (gm.State == GameState.Paused && !MapOpen);
            if (gm.State == GameState.Paused && MapOpen && (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.M)))
            {
                MapOpen = false;
                return;
            }
            if (!inMenu) return;

            BuildItems();
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) sel = (sel - 1 + items.Count) % items.Count;
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) sel = (sel + 1) % items.Count;
            if (page == Page.Settings)
            {
                if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) ChangeSetting(sel, -1);
                if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) ChangeSetting(sel, 1);
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Activate(sel);
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (page == Page.Settings) { page = settingsBack; sel = 0; }
                else if (page == Page.Pause) gm.Resume();
            }
        }

        void BuildItems()
        {
            items.Clear();
            var gm = GameManager.I;
            switch (page)
            {
                case Page.Main:
                    if (gm.HasSave) items.Add("ПРОДОВЖИТИ");
                    items.Add("НОВА ГРА");
                    items.Add("НАЛАШТУВАННЯ");
                    items.Add("ВИХІД");
                    break;
                case Page.Pause:
                    items.Add("ПРОДОВЖИТИ");
                    items.Add("КАРТА");
                    items.Add("ЗБЕРЕГТИ ГРУ");
                    items.Add("НАЛАШТУВАННЯ");
                    items.Add("ГОЛОВНЕ МЕНЮ");
                    items.Add("ВИХІД З ГРИ");
                    break;
                case Page.Settings:
                    items.Add("ЧУТЛИВІСТЬ МИШІ");
                    items.Add("ІНВЕРСІЯ ОСІ Y");
                    items.Add("ПОЛЕ ЗОРУ");
                    items.Add("ЯКІСТЬ ГРАФІКИ");
                    items.Add("ЛЮДИ І ТРАФІК");
                    items.Add("ПОСТ-ОБРОБКА");
                    items.Add("НАЗАД");
                    break;
            }
            if (sel >= items.Count) sel = items.Count - 1;
            if (sel < 0) sel = 0;
        }

        void Activate(int i)
        {
            var gm = GameManager.I;
            if (i < 0 || i >= items.Count) return;
            string it = items[i];
            switch (it)
            {
                case "ПРОДОВЖИТИ":
                    if (page == Page.Main) gm.ContinueGame(); else gm.Resume();
                    break;
                case "НОВА ГРА": gm.StartNewGame(); break;
                case "НАЛАШТУВАННЯ": settingsBack = page; page = Page.Settings; sel = 0; break;
                case "ВИХІД":
                case "ВИХІД З ГРИ": gm.QuitGame(); break;
                case "КАРТА": MapOpen = true; break;
                case "ЗБЕРЕГТИ ГРУ": gm.SaveGame(); break;
                case "ГОЛОВНЕ МЕНЮ": gm.SaveGame(); gm.EnterMainMenu(); break;
                case "НАЗАД": page = settingsBack; sel = 0; break;
                default: if (page == Page.Settings) ChangeSetting(i, 1); break;
            }
        }

        void ChangeSetting(int i, int dir)
        {
            var rig = GameManager.I.Rig;
            switch (i)
            {
                case 0:
                    rig.Sensitivity = Mathf.Clamp(Mathf.Round((rig.Sensitivity + dir * 0.5f) * 10f) / 10f, 0.5f, 10f);
                    PlayerPrefs.SetFloat("gtz_sens", rig.Sensitivity);
                    break;
                case 1:
                    rig.InvertY = !rig.InvertY;
                    PlayerPrefs.SetInt("gtz_invert", rig.InvertY ? 1 : 0);
                    break;
                case 2:
                    rig.BaseFov = Mathf.Clamp(rig.BaseFov + dir * 5f, 50f, 90f);
                    PlayerPrefs.SetFloat("gtz_fov", rig.BaseFov);
                    break;
                case 3:
                    int n = QualitySettings.names.Length;
                    int q = (QualitySettings.GetQualityLevel() + dir + n) % n;
                    QualitySettings.SetQualityLevel(q, true);
                    QualitySettings.shadowDistance = 220f;
                    PlayerPrefs.SetInt("gtz_quality", q);
                    break;
                case 4:
                    int dn = (PlayerPrefs.GetInt("gtz_traffic", 1) + dir + 3) % 3;
                    PlayerPrefs.SetInt("gtz_traffic", dn);
                    if (TrafficManager.I != null) TrafficManager.I.ApplyDensity();
                    if (PedestrianManager.I != null) PedestrianManager.I.ApplyDensity();
                    break;
                case 5:
                    PostFX.SetEnabled(!PostFX.Enabled);
                    break;
            }
            PlayerPrefs.Save();
        }

        string SettingValue(int i)
        {
            var rig = GameManager.I.Rig;
            switch (i)
            {
                case 0: return rig.Sensitivity.ToString("0.0");
                case 1: return rig.InvertY ? "ТАК" : "НІ";
                case 2: return Mathf.RoundToInt(rig.BaseFov) + "°";
                case 3: return QualitySettings.names[QualitySettings.GetQualityLevel()];
                case 4: return new[] { "МАЛО", "СЕРЕДНЬО", "БАГАТО" }[Mathf.Clamp(PlayerPrefs.GetInt("gtz_traffic", 1), 0, 2)];
                case 5: return PostFX.Enabled ? "УВІМК." : "ВИМК.";
            }
            return "";
        }

        // ------------------------------------------------------------ styles

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            Font f = null;
            try { f = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI", "Arial" }, 32); } catch { f = null; }
            if (f == null) f = Compat.DefaultFont;
            sTitle = Style(f, 150, FontStyle.Bold, TextAnchor.UpperLeft);
            sSub = Style(f, 26, FontStyle.Bold, TextAnchor.UpperLeft);
            sItem = Style(f, 38, FontStyle.Bold, TextAnchor.MiddleLeft);
            sValue = Style(f, 32, FontStyle.Bold, TextAnchor.MiddleRight);
            sSmall = Style(f, 21, FontStyle.Normal, TextAnchor.UpperLeft);
            sSmall.wordWrap = true;
            sMoney = Style(f, 46, FontStyle.Bold, TextAnchor.MiddleRight);
            sStreet = Style(f, 34, FontStyle.Bold, TextAnchor.LowerRight);
            sDistrict = Style(f, 22, FontStyle.Normal, TextAnchor.LowerRight);
            sNotify = Style(f, 22, FontStyle.Normal, TextAnchor.UpperLeft);
            sNotify.wordWrap = true;
            sBig = Style(f, 120, FontStyle.Bold, TextAnchor.MiddleCenter);
            sCenter = Style(f, 26, FontStyle.Bold, TextAnchor.MiddleCenter);
            sMapLabel = Style(f, 18, FontStyle.Bold, TextAnchor.MiddleCenter);
        }

        static GUIStyle Style(Font f, int size, FontStyle fs, TextAnchor a)
        {
            var s = new GUIStyle();
            s.font = f;
            s.fontSize = size;
            s.fontStyle = fs;
            s.alignment = a;
            s.normal.textColor = Color.white;
            s.richText = false;
            return s;
        }

        static void Text(Rect r, string text, GUIStyle s, Color c, float outline = 2f, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            Color old = s.normal.textColor;
            if (outline > 0f)
            {
                s.normal.textColor = new Color(0, 0, 0, 0.75f * alpha);
                GUI.Label(new Rect(r.x + outline, r.y + outline, r.width, r.height), text, s);
                GUI.Label(new Rect(r.x - outline * 0.5f, r.y + outline, r.width, r.height), text, s);
            }
            s.normal.textColor = new Color(c.r, c.g, c.b, c.a * alpha);
            GUI.Label(r, text, s);
            s.normal.textColor = old;
        }

        static void Box(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Tex.White);
            GUI.color = old;
        }

        static void Img(Rect r, Texture t, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, t);
            GUI.color = old;
        }

        static void RotatedImg(Rect r, Texture t, Color c, float angle)
        {
            Matrix4x4 m = GUI.matrix;
            Vector3 pivot = new Vector3(r.center.x, r.center.y, 0);
            GUI.matrix = m * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, angle), Vector3.one) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
            Img(r, t, c);
            GUI.matrix = m;
        }

        // ------------------------------------------------------------ OnGUI

        void OnGUI()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            EnsureStyles();
            scale = Screen.height / RefH;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            switch (gm.State)
            {
                case GameState.Loading: DrawLoading(); break;
                case GameState.MainMenu: DrawMenu(true); break;
                case GameState.Playing:
                    DrawHUD();
                    if (MapOpen) DrawMap();
                    break;
                case GameState.Paused:
                    DrawHUD();
                    if (MapOpen) DrawMap(); else DrawMenu(false);
                    break;
                case GameState.Dead:
                    DrawHUD();
                    DrawBigText();
                    break;
            }
        }

        void DrawLoading()
        {
            Box(new Rect(0, 0, VW, RefH), new Color(0.03f, 0.03f, 0.05f));
            Img(new Rect(0, RefH * 0.45f, VW, RefH * 0.55f), Tex.VGradient, new Color(1f, 1f, 1f, 0.35f));
            float x = 120;
            Text(new Rect(x, RefH - 420, 1400, 170), "ЖИТОМИР", sTitle, Color.white, 0f);
            Box(new Rect(x + 6, RefH - 250, 90, 6), Pink);
            Text(new Rect(x + 112, RefH - 262, 900, 34), "ВУЛИЦІ ПОЛІССЯ", sSub, Pink, 0f);
            var city = CityGenerator.I;
            float p = city != null ? city.Progress : 0f;
            Box(new Rect(x, RefH - 150, VW - 2 * x, 4), new Color(1, 1, 1, 0.12f));
            Box(new Rect(x, RefH - 150, (VW - 2 * x) * p, 4), Pink);
            Text(new Rect(x, RefH - 136, 900, 34), (city != null ? city.Status : "").ToUpper(), sSub, Dim, 0f);
            Text(new Rect(VW - x - 300, RefH - 136, 300, 34), Mathf.RoundToInt(p * 100) + "%", RightAligned(sSub), Color.white, 0f);
            Text(new Rect(x, RefH - 90, VW - 2 * x, 40), Tips[tipIndex], sSmall, Dim, 0f);
            Spinner(new Vector2(VW - x - 20, 100), 16f);
        }

        static void Spinner(Vector2 c, float r)
        {
            float t = Time.unscaledTime * 6f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                float alpha = Mathf.Repeat(i / 8f - t / (Mathf.PI * 2f), 1f);
                Box(new Rect(c.x + Mathf.Cos(a) * r - 3, c.y + Mathf.Sin(a) * r - 3, 6, 6), new Color(1, 1, 1, 0.15f + alpha * 0.85f));
            }
        }

        static GUIStyle Center(GUIStyle s)
        {
            var c = new GUIStyle(s);
            c.alignment = TextAnchor.UpperCenter;
            return c;
        }

        void DrawMenu(bool mainMenu)
        {
            BuildItems();
            // Затемнение: сверху и снизу — чтобы картинка города оставалась видна в центре
            Box(new Rect(0, 0, VW, RefH), new Color(0.02f, 0.02f, 0.04f, mainMenu ? 0.25f : 0.6f));
            Img(new Rect(0, 0, 1100, RefH), Tex.HGradient, new Color(0.02f, 0.02f, 0.04f, 0.9f));

            float x = 120;
            if (mainMenu)
            {
                Text(new Rect(x, 110, 1400, 170), "ЖИТОМИР", sTitle, Color.white, 0f);
                Box(new Rect(x + 6, 286, 90, 6), Pink);
                Text(new Rect(x + 112, 274, 900, 34), "GTZ  ·  ВУЛИЦІ ПОЛІССЯ", sSub, Pink, 0f);
            }
            else
            {
                Text(new Rect(x, 110, 1200, 170), page == Page.Settings ? "НАЛАШТУВАННЯ" : "ПАУЗА", Sized(sTitle, 110), Color.white, 0f);
                Box(new Rect(x + 6, 250, 90, 6), Pink);
            }
            if (mainMenu && page == Page.Settings)
                Text(new Rect(x + 112, 318, 900, 34), "НАЛАШТУВАННЯ", sSub, Dim, 0f);

            // Карточки статистики в паузе
            if (!mainMenu && page == Page.Pause)
            {
                var gm = GameManager.I;
                var p = gm.Player;
                StatCard(new Rect(x, 290, 230, 96), "ГАМАНЕЦЬ", "₴" + FormatMoney(p.Money), new Color(0.55f, 1f, 0.6f));
                StatCard(new Rect(x + 246, 290, 230, 96), "ЧАС У ГРІ", FormatTime(gm.PlayTimeSeconds), Color.white);
                int st = gm.Wanted != null ? gm.Wanted.Stars : 0;
                StatCard(new Rect(x + 492, 290, 230, 96), "РОЗШУК", st > 0 ? st + " / 5" : "—", st > 0 ? Pink : Dim);
            }

            float y = 430;
            float iw = page == Page.Settings ? 820 : 620;
            for (int i = 0; i < items.Count; i++)
            {
                Rect r = new Rect(x, y + i * 66, iw, 56);
                if (mouseMoved && Event.current.type == EventType.Repaint && r.Contains(Event.current.mousePosition)) sel = i;
                bool s = i == sel;
                if (s)
                {
                    Box(r, new Color(1f, 1f, 1f, 0.92f));
                    Box(new Rect(r.x, r.y, 6, r.height), Pink);
                }
                else Box(r, PanelLight);
                Color tc = s ? new Color(0.05f, 0.05f, 0.07f) : new Color(1f, 1f, 1f, 0.85f);
                Text(new Rect(r.x + 24, r.y, 60, r.height), (i + 1).ToString("00"), Sized(sItem, 22), s ? Pink : new Color(1, 1, 1, 0.35f), 0f);
                Text(new Rect(r.x + 74, r.y, r.width - 90, r.height), items[i], sItem, tc, 0f);
                if (page == Page.Settings && i < 6)
                    Text(new Rect(r.x, r.y, r.width - 24, r.height), "‹  " + SettingValue(i) + "  ›", sValue, s ? new Color(0.1f, 0.1f, 0.12f) : Teal, 0f);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    sel = i;
                    Activate(i);
                }
            }

            if (Event.current.type == EventType.Repaint) mouseMoved = false;
            // Нижняя панель подсказок клавиш
            Box(new Rect(0, RefH - 64, VW, 64), new Color(0, 0, 0, 0.55f));
            float hx = x;
            if (page == Page.Settings) { hx = KeyHint(hx, "↑↓", "Вибір"); hx = KeyHint(hx, "←→", "Змінити"); KeyHint(hx, "Esc", "Назад"); }
            else { hx = KeyHint(hx, "↑↓", "Вибір"); hx = KeyHint(hx, "Enter", "Підтвердити"); if (!mainMenu) KeyHint(hx, "Esc", "Продовжити"); }
            if (mainMenu)
            {
                Text(new Rect(VW - 940, RefH - 50, 900, 36), "GTZ " + Version + "  ·  Житомир  ·  Дані карти © OpenStreetMap contributors", RightAligned(sSmall), Dim, 0f);
                // Карточка «новини міста»
                Rect nc = new Rect(VW - 560, RefH - 330, 480, 230);
                Box(nc, Panel);
                Box(new Rect(nc.x, nc.y, nc.width, 4), Teal);
                Text(new Rect(nc.x + 24, nc.y + 20, 440, 30), "НОВИНИ МІСТА", sSub, Teal, 0f);
                Text(new Rect(nc.x + 24, nc.y + 62, 440, 160), Tips[tipIndex], sNotify, Color.white, 0f);
            }
        }

        static float KeyHint(float x, string key, string label)
        {
            var ks = Sized(GameUI.I.sCenter, 18);
            float kw = Mathf.Max(40f, ks.CalcSize(new GUIContent(key)).x + 20f);
            Rect kr = new Rect(x, 1080 - 48, kw, 32);
            Box(kr, new Color(1, 1, 1, 0.9f));
            Text(kr, key, CenterMid(ks), new Color(0.05f, 0.05f, 0.07f), 0f);
            var ls = GameUI.I.sSmall;
            float lw = ls.CalcSize(new GUIContent(label)).x;
            Text(new Rect(x + kw + 10, 1080 - 46, lw + 10, 32), label, ls, Color.white, 0f);
            return x + kw + lw + 44f;
        }

        void StatCard(Rect r, string label, string value, Color vc)
        {
            Box(r, Panel);
            Box(new Rect(r.x, r.y, 4, r.height), Pink);
            Text(new Rect(r.x + 20, r.y + 12, r.width - 30, 26), label, Sized(sSub, 18), Dim, 0f);
            Text(new Rect(r.x + 20, r.y + 40, r.width - 30, 48), value, Sized(sItem, 34), vc, 0f);
        }

        static readonly Dictionary<long, GUIStyle> sized = new Dictionary<long, GUIStyle>();
        static GUIStyle Sized(GUIStyle s, int size)
        {
            long key = ((long)s.GetHashCode() << 8) ^ size;
            GUIStyle c;
            if (!sized.TryGetValue(key, out c)) { c = new GUIStyle(s); c.fontSize = size; sized[key] = c; }
            return c;
        }

        static string FormatMoney(int m)
        {
            return m.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", " ");
        }

        static GUIStyle RightAligned(GUIStyle s)
        {
            var c = new GUIStyle(s);
            c.alignment = TextAnchor.UpperRight;
            return c;
        }

        static string FormatTime(float s)
        {
            int t = Mathf.FloorToInt(s);
            return (t / 3600) + ":" + (t / 60 % 60).ToString("00") + ":" + (t % 60).ToString("00");
        }

        // ------------------------------------------------------------ HUD

        void DrawHUD()
        {
            var gm = GameManager.I;
            var p = gm.Player;
            if (p == null) return;

            DrawMinimap(gm, p);

            // Здоровье — полоса под миникартой
            Rect hb = new Rect(40, RefH - 40 - 10, 360, 10);
            Box(hb, new Color(0, 0, 0, 0.55f));
            float hp = Mathf.Clamp01(p.Health / p.MaxHealth);
            Color hc = hp > 0.3f ? new Color(0.36f, 0.86f, 0.46f) : (Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.3f ? new Color(1f, 0.25f, 0.2f) : new Color(0.6f, 0.12f, 0.1f));
            Box(new Rect(hb.x, hb.y, hb.width * hp, hb.height), hc);

            // Деньги — правый верх, на тёмной подложке
            string money = "₴" + FormatMoney(p.Money);
            float mw = sMoney.CalcSize(new GUIContent(money)).x + 44;
            Rect mr = new Rect(VW - 40 - mw, 36, mw, 62);
            Box(mr, new Color(0, 0, 0, 0.45f));
            Box(new Rect(mr.xMax - 4, mr.y, 4, mr.height), new Color(0.55f, 1f, 0.6f));
            Text(new Rect(mr.x, mr.y, mr.width - 22, mr.height), money, sMoney, new Color(0.62f, 1f, 0.66f), 2f);

            // Звёзды розыска
            var ws = gm.Wanted;
            int stars = ws != null ? ws.Stars : 0;
            bool blink = stars > 0 && !ws.PlayerSeen;
            float blinkA = blink ? (Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.4f ? 1f : 0.35f) : 1f;
            for (int i = 0; i < 5; i++)
            {
                Rect r = new Rect(VW - 40 - (5 - i) * 46, 110, 40, 40);
                Img(new Rect(r.x + 2, r.y + 2, r.width, r.height), Tex.Star, new Color(0, 0, 0, 0.55f));
                bool on = i < stars;
                Img(r, Tex.Star, on ? new Color(1f, 0.82f, 0.35f, blinkA) : new Color(1, 1, 1, 0.16f));
            }

            // Улица / район — правый низ, с акцентной чертой
            var city = gm.City;
            if (city != null)
            {
                Vector3 pos = gm.FocusPoint;
                string street = city.StreetNameAt(pos);
                string district = city.DistrictAt(pos);
                Text(new Rect(VW - 960, RefH - 112, 900, 48), street, sStreet, Color.white, 2f);
                Text(new Rect(VW - 960, RefH - 64, 900, 30), district.ToUpper(), sDistrict, Pink, 1.5f);
                Box(new Rect(VW - 52, RefH - 108, 4, 72), Pink);
            }

            // Машина — спидометр-дуга
            var vc = p.CurrentVehicle;
            if (vc != null)
            {
                DrawSpeedo(new Vector2(VW - 150, RefH - 300), vc);
                Text(new Rect(VW - 700, RefH - 168, 640, 30), vc.ModelName + (vc.IsPolice ? "   ·   [E] сирена" : ""), sDistrict, Dim, 1.5f);
                if (vc.Health < 300f) Text(new Rect(VW - 700, RefH - 470, 640, 30), "АВТО ПОШКОДЖЕНЕ", sDistrict, new Color(1f, 0.5f, 0.3f), 1.5f);
            }
            else if (p.NearbyVehicle != null && gm.State == GameState.Playing)
            {
                string act = (p.NearbyVehicle.Driver == DriverType.AI ? "Викинути водія  ·  " : "Сісти  ·  ") + p.NearbyVehicle.ModelName;
                Prompt(new Vector2(VW * 0.5f, RefH - 170), "F", act);
            }
            if (p.InWater && vc == null) Text(new Rect(VW * 0.5f - 400, RefH - 240, 800, 40), "Ви у Тетереві — пливіть до берега", sCenter, new Color(0.6f, 0.85f, 1f), 2f);

            // Затримання
            if (ws != null && ws.BustProgress > 0.01f)
            {
                Rect bb = new Rect(VW * 0.5f - 200, RefH - 140, 400, 12);
                Text(new Rect(bb.x, bb.y - 44, 400, 40), "ЗАТРИМАННЯ…", sCenter, new Color(0.5f, 0.7f, 1f), 2f);
                Box(new Rect(bb.x - 2, bb.y - 2, bb.width + 4, bb.height + 4), new Color(0, 0, 0, 0.6f));
                Box(new Rect(bb.x, bb.y, bb.width * ws.BustProgress, bb.height), new Color(0.3f, 0.5f, 1f));
            }

            DrawHelpAndNotify();
        }

        void DrawSpeedo(Vector2 c, VehicleController vc)
        {
            float kmh = vc.Speed * 3.6f;
            float maxK = Mathf.Max(60f, vc.MaxSpeed * 3.6f);
            float k = Mathf.Clamp01(kmh / maxK);
            const int segs = 30;
            float r = 96f;
            Img(new Rect(c.x - r - 22, c.y - r - 22, (r + 22) * 2, (r + 22) * 2), Tex.Circle, new Color(0, 0, 0, 0.45f));
            for (int i = 0; i < segs; i++)
            {
                float t = i / (float)(segs - 1);
                float ang = Mathf.Lerp(135f, 405f, t);
                float rad = ang * Mathf.Deg2Rad;
                Vector2 pnt = c + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * r;
                bool on = t <= k;
                Color col = on ? (t > 0.8f ? new Color(1f, 0.3f, 0.2f) : Pink) : new Color(1, 1, 1, 0.15f);
                RotatedImg(new Rect(pnt.x - 3, pnt.y - 9, 6, 18), Tex.White, col, ang + 90f);
            }
            Text(new Rect(c.x - 100, c.y - 46, 200, 70), Mathf.RoundToInt(kmh).ToString(), CenterMid(Sized(sMoney, 58)), Color.white, 0f);
            Text(new Rect(c.x - 100, c.y + 20, 200, 28), "КМ/ГОД", CenterMid(sDistrict), Dim, 0f);
            // полоса состояния авто
            float hpc = Mathf.Clamp01(vc.Health / 1000f);
            Box(new Rect(c.x - 50, c.y + 56, 100, 5), new Color(1, 1, 1, 0.15f));
            Box(new Rect(c.x - 50, c.y + 56, 100 * hpc, 5), hpc > 0.3f ? Teal : new Color(1f, 0.35f, 0.25f));
        }

        void Prompt(Vector2 c, string key, string label)
        {
            float lw = sCenter.CalcSize(new GUIContent(label)).x;
            float w = 44 + 16 + lw + 28;
            Rect r = new Rect(c.x - w * 0.5f, c.y - 24, w, 48);
            Box(r, Panel);
            Rect kr = new Rect(r.x + 8, r.y + 8, 36, 32);
            Box(kr, Color.white);
            Text(kr, key, CenterMid(sCenter), new Color(0.05f, 0.05f, 0.07f), 0f);
            Text(new Rect(kr.xMax + 16, r.y, lw + 10, r.height), label, CenterMid(sCenter), Color.white, 0f);
        }

        void DrawMinimap(GameManager gm, PlayerController p)
        {
            var mm = gm.Minimap;
            if (mm == null || mm.MiniRT == null) return;
            Rect r = new Rect(40, RefH - 40 - 20 - 230, 360, 230);
            Box(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), new Color(0, 0, 0, 0.6f));
            GUI.DrawTexture(r, mm.MiniRT, ScaleMode.ScaleAndCrop, false);

            // Полиция
            var ws = gm.Wanted;
            if (ws != null)
            {
                bool flash = Mathf.Repeat(Time.unscaledTime, 0.5f) < 0.25f;
                foreach (var u in ws.Units)
                {
                    if (u == null) continue;
                    Vector2 v = mm.WorldToMini(u.transform.position);
                    float bx = r.x + Mathf.Clamp(v.x, 0.03f, 0.97f) * r.width;
                    float by = r.y + Mathf.Clamp(v.y, 0.04f, 0.96f) * r.height;
                    Img(new Rect(bx - 8, by - 8, 16, 16), Tex.Circle, u.Retreating ? new Color(0.6f, 0.6f, 0.6f) : (flash ? new Color(1f, 0.2f, 0.2f) : new Color(0.25f, 0.45f, 1f)));
                }
                if (ws.Stars > 0 && !ws.PlayerSeen)
                {
                    Vector2 v = mm.WorldToMini(ws.LastKnownPos);
                    Img(new Rect(r.x + v.x * r.width - 6, r.y + v.y * r.height - 6, 12, 12), Tex.Circle, new Color(1f, 1f, 1f, 0.5f));
                }
            }

            // Игрок
            float angle = p.Yaw - gm.Rig.Yaw;
            RotatedImg(new Rect(r.center.x - 13, r.center.y - 13, 26, 26), Tex.Arrow, Color.white, angle);

            // Север
            float nAng = -gm.Rig.Yaw * Mathf.Deg2Rad;
            Vector2 n = new Vector2(Mathf.Sin(nAng), -Mathf.Cos(nAng));
            float k = Mathf.Min((r.width * 0.5f - 14) / Mathf.Max(0.01f, Mathf.Abs(n.x)), (r.height * 0.5f - 14) / Mathf.Max(0.01f, Mathf.Abs(n.y)));
            Vector2 np = r.center + n * k;
            Img(new Rect(np.x - 12, np.y - 12, 24, 24), Tex.Circle, new Color(0, 0, 0, 0.7f));
            Text(new Rect(np.x - 12, np.y - 12, 24, 24), "П", CenterMid(sMapLabel), Color.white, 0f);
        }

        static GUIStyle CenterMid(GUIStyle s)
        {
            var c = new GUIStyle(s);
            c.alignment = TextAnchor.MiddleCenter;
            return c;
        }

        void DrawHelpAndNotify()
        {
            float y = 40;
            if (helpPinned || Time.unscaledTime < helpUntil)
            {
                string help =
                    "WASD — рух / керування\n" +
                    "Shift — біг     Пробіл — стрибок / ручник\n" +
                    "Миша — камера     F — сісти / вийти з авто\n" +
                    "M — карта     Esc — пауза     H — підказки\n" +
                    "F1 — +1 зірка (тест)     F2 — зняти розшук";
                Rect hr = new Rect(40, y, 560, 160);
                Box(hr, Panel);
                Box(new Rect(hr.x, hr.y, 4, hr.height), Teal);
                Text(new Rect(hr.x + 22, hr.y + 14, hr.width - 34, hr.height - 20), help, sNotify, Color.white, 0f);
                y += 176;
            }

            float age = Time.unscaledTime - notifyTime;
            if (!string.IsNullOrEmpty(notifyText) && age < 5f)
            {
                float a = Mathf.Clamp01((5f - age) / 0.6f);
                float h = sNotify.CalcHeight(new GUIContent(notifyText), 500) + 32;
                Rect nr = new Rect(40, y, 560, h);
                Box(nr, new Color(Panel.r, Panel.g, Panel.b, Panel.a * a));
                Box(new Rect(nr.x, nr.y, 4, nr.height), new Color(Pink.r, Pink.g, Pink.b, a));
                Text(new Rect(nr.x + 22, nr.y + 16, 500, h - 20), notifyText, sNotify, Color.white, 0f, a);
            }
        }

        void DrawBigText()
        {
            if (string.IsNullOrEmpty(bigText)) return;
            float age = Time.unscaledTime - bigTime;
            float a = Mathf.Clamp01(age / 0.5f);
            Box(new Rect(0, 0, VW, RefH), new Color(0, 0, 0, 0.45f * a));
            Box(new Rect(0, RefH * 0.5f - 90, VW, 180), new Color(0, 0, 0, 0.55f * a));
            Box(new Rect(0, RefH * 0.5f - 90, VW, 3), new Color(bigColor.r, bigColor.g, bigColor.b, a));
            Box(new Rect(0, RefH * 0.5f + 87, VW, 3), new Color(bigColor.r, bigColor.g, bigColor.b, a));
            Text(new Rect(0, RefH * 0.5f - 90, VW, 180), bigText, sBig, bigColor, 4f, a);
        }

        // ------------------------------------------------------------ Map

        float mapZoom = 1f;

        void DrawMap()
        {
            var gm = GameManager.I;
            var mm = gm.Minimap;
            if (mm == null || mm.FullMap == null) return;
            Box(new Rect(0, 0, VW, RefH), new Color(0.02f, 0.02f, 0.04f, 0.94f));
            float size = RefH - 120;
            Rect r = new Rect(VW * 0.5f - size * 0.5f, 60, size, size);
            Box(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(1, 1, 1, 0.25f));

            // Масштаб: колесо мыши или +/-
            var ev = Event.current;
            if (ev.type == EventType.ScrollWheel) { mapZoom = Mathf.Clamp(mapZoom * (ev.delta.y < 0 ? 1.5f : 1f / 1.5f), 1f, 6f); ev.Use(); }
            if (ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Equals || ev.keyCode == KeyCode.KeypadPlus)) mapZoom = Mathf.Min(6f, mapZoom * 1.5f);
            if (ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Minus || ev.keyCode == KeyCode.KeypadMinus)) mapZoom = Mathf.Max(1f, mapZoom / 1.5f);

            float vs = 1f / mapZoom;
            Vector2 pc = mm.WorldToFullMap(gm.FocusPoint);
            float left = Mathf.Clamp(pc.x - vs * 0.5f, 0f, 1f - vs), top = Mathf.Clamp(pc.y - vs * 0.5f, 0f, 1f - vs);
            GUI.DrawTextureWithTexCoords(r, mm.FullMap, new Rect(left, 1f - top - vs, vs, vs), false);

            GUI.BeginGroup(r);
            System.Func<Vector3, Vector2> toLocal = w =>
            {
                Vector2 m = mm.WorldToFullMap(w);
                return new Vector2((m.x - left) / vs * size, (m.y - top) / vs * size);
            };
            var map = gm.City.Map;
            var dStyle = Sized(sMapLabel, mapZoom >= 2f ? 18 : 14);
            foreach (var d in map.districts)
            {
                Vector2 v = toLocal(new Vector3(d.x, 0, d.z));
                Text(new Rect(v.x - 120, v.y - 15, 240, 30), d.name.ToUpper(), dStyle, new Color(1f, 1f, 1f, 0.55f), 1.5f);
            }
            foreach (var l in map.landmarks)
            {
                if (l.type == "plaza") continue;
                Vector2 v = toLocal(new Vector3(l.x, 0, l.z));
                Img(new Rect(v.x - 7, v.y - 7, 14, 14), Tex.Circle, Pink);
                Text(new Rect(v.x - 150, v.y + 6, 300, 24), l.name, sMapLabel, new Color(1f, 0.9f, 0.75f), 1.5f);
            }
            var ws = gm.Wanted;
            if (ws != null)
                foreach (var u in ws.Units)
                {
                    if (u == null) continue;
                    Vector2 v = toLocal(u.transform.position);
                    Img(new Rect(v.x - 6, v.y - 6, 12, 12), Tex.Circle, new Color(0.3f, 0.5f, 1f));
                }
            var p = gm.Player;
            Vector2 pv = toLocal(gm.FocusPoint);
            Img(new Rect(pv.x - 18, pv.y - 18, 36, 36), Tex.Circle, new Color(0, 0, 0, 0.5f));
            RotatedImg(new Rect(pv.x - 14, pv.y - 14, 28, 28), Tex.Arrow, Teal, p.Yaw);
            GUI.EndGroup();

            string attr = string.IsNullOrEmpty(map.attribution) ? "" : "   ·   Дані карти © OpenStreetMap contributors";
            Text(new Rect(r.x - 200, r.yMax + 12, size + 400, 40), "КАРТА ЖИТОМИРА   ·   колесо миші / +− — масштаб   ·   M / Esc — закрити" + attr, CenterMid(sSmall), Dim, 0f);
        }
    }
}
