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

        static readonly Color Pink = new Color(1f, 0.36f, 0.62f);
        static readonly Color Teal = new Color(0.3f, 0.95f, 0.85f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);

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
            }
            return "";
        }

        // ------------------------------------------------------------ styles

        void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            Font f = Compat.DefaultFont;
            sTitle = Style(f, 132, FontStyle.BoldAndItalic, TextAnchor.UpperLeft);
            sSub = Style(f, 30, FontStyle.Bold, TextAnchor.UpperLeft);
            sItem = Style(f, 46, FontStyle.BoldAndItalic, TextAnchor.MiddleLeft);
            sValue = Style(f, 40, FontStyle.Bold, TextAnchor.MiddleRight);
            sSmall = Style(f, 22, FontStyle.Normal, TextAnchor.UpperLeft);
            sSmall.wordWrap = true;
            sMoney = Style(f, 50, FontStyle.Bold, TextAnchor.UpperRight);
            sStreet = Style(f, 40, FontStyle.BoldAndItalic, TextAnchor.LowerRight);
            sDistrict = Style(f, 26, FontStyle.Italic, TextAnchor.LowerRight);
            sNotify = Style(f, 24, FontStyle.Normal, TextAnchor.UpperLeft);
            sNotify.wordWrap = true;
            sBig = Style(f, 110, FontStyle.BoldAndItalic, TextAnchor.MiddleCenter);
            sCenter = Style(f, 28, FontStyle.Bold, TextAnchor.MiddleCenter);
            sMapLabel = Style(f, 20, FontStyle.Bold, TextAnchor.MiddleCenter);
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
            GUI.DrawTexture(new Rect(0, 0, VW, RefH), Tex.VGradient);
            float cx = VW * 0.5f;
            Text(new Rect(cx - 600, 300, 1200, 160), "ЖИТОМИР", Center(sTitle), Color.white, 5f);
            Text(new Rect(cx - 600, 450, 1200, 50), "ВУЛИЦІ ПОЛІССЯ", Center(sSub), Teal, 2f);
            var city = CityGenerator.I;
            float p = city != null ? city.Progress : 0f;
            Box(new Rect(cx - 400, 700, 800, 10), new Color(0, 0, 0, 0.5f));
            Box(new Rect(cx - 400, 700, 800 * p, 10), Pink);
            Text(new Rect(cx - 400, 720, 800, 40), "Завантаження: " + (city != null ? city.Status : "") + "  " + Mathf.RoundToInt(p * 100) + "%", Center(sSmall), Color.white, 1f);
            Text(new Rect(cx - 500, 950, 1000, 60), Tips[tipIndex], Center(sSmall), Dim, 1f);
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
            if (!mainMenu) Box(new Rect(0, 0, VW, RefH), new Color(0.05f, 0.02f, 0.1f, 0.55f));
            Img(new Rect(0, 0, 900, RefH), Tex.HGradient, new Color(0.14f, 0.02f, 0.22f, 0.92f));
            Img(new Rect(0, RefH - 6, VW, 6), Tex.White, Pink);

            float x = 120;
            if (page == Page.Settings)
            {
                Text(new Rect(x, 150, 900, 100), "НАЛАШТУВАННЯ", sItem, Color.white, 3f);
            }
            else if (mainMenu)
            {
                Text(new Rect(x + 4, 110, 900, 40), "GTZ  ·  ЕТАП 2", sSub, Pink, 2f);
                Text(new Rect(x + 6, 156, 1200, 160), "ЖИТОМИР", sTitle, Pink, 0f, 0.9f);
                Text(new Rect(x, 150, 1200, 160), "ЖИТОМИР", sTitle, Color.white, 0f);
                Text(new Rect(x + 6, 300, 900, 40), "В У Л И Ц І   П О Л І С С Я", sSub, Teal, 2f);
            }
            else
            {
                Text(new Rect(x, 150, 900, 100), "ПАУЗА", sTitle, Color.white, 3f);
                var p = GameManager.I.Player;
                Text(new Rect(x + 6, 300, 900, 40), "Гаманець: ₴" + p.Money + "   ·   Час у грі: " + FormatTime(GameManager.I.PlayTimeSeconds), sSub, Teal, 2f);
            }

            float y = 440;
            for (int i = 0; i < items.Count; i++)
            {
                Rect r = new Rect(x, y + i * 74, 700, 64);
                if (mouseMoved && Event.current.type == EventType.Repaint && r.Contains(Event.current.mousePosition)) sel = i;
                bool s = i == sel;
                if (s)
                {
                    Img(new Rect(x - 20, r.y + 4, 760, 56), Tex.HGradient, new Color(1f, 0.36f, 0.62f, 0.45f));
                    Box(new Rect(x - 20, r.y + 4, 8, 56), Pink);
                }
                Text(new Rect(r.x + (s ? 18 : 0), r.y, r.width, r.height), items[i], sItem, s ? Color.white : new Color(0.85f, 0.85f, 0.9f, 0.75f), 2f);
                if (page == Page.Settings && i < 5)
                    Text(new Rect(r.x, r.y, 720, r.height), "‹  " + SettingValue(i) + "  ›", sValue, s ? Teal : Dim, 2f);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    sel = i;
                    Activate(i);
                }
            }

            if (Event.current.type == EventType.Repaint) mouseMoved = false;
            string hint = page == Page.Settings ? "↑↓ вибір     ←→ змінити     Esc назад" : "↑↓ вибір     Enter підтвердити" + (mainMenu ? "" : "     Esc продовжити");
            Text(new Rect(x, RefH - 70, 1000, 40), hint, sSmall, Dim, 1f);
            if (mainMenu) Text(new Rect(VW - 640, RefH - 70, 600, 40), "Стилізований Житомир · Unity", RightAligned(sSmall), Dim, 1f);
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

            // Здоровье
            Rect hb = new Rect(40, RefH - 40 - 12, 360, 12);
            Box(new Rect(hb.x - 3, hb.y - 3, hb.width + 6, hb.height + 6), new Color(0, 0, 0, 0.6f));
            float hp = p.Health / p.MaxHealth;
            Box(new Rect(hb.x, hb.y, hb.width * hp, hb.height), hp > 0.3f ? new Color(0.35f, 0.85f, 0.4f) : new Color(0.95f, 0.25f, 0.25f));

            // Деньги
            Text(new Rect(VW - 440, 28, 400, 60), "₴" + p.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(",", " "), sMoney, new Color(0.55f, 1f, 0.6f), 3f);

            // Звёзды розыска
            var ws = gm.Wanted;
            int stars = ws != null ? ws.Stars : 0;
            bool blink = stars > 0 && !ws.PlayerSeen;
            float blinkA = blink ? (Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.4f ? 1f : 0.35f) : 1f;
            for (int i = 0; i < 5; i++)
            {
                Rect r = new Rect(VW - 40 - (5 - i) * 50, 94, 44, 44);
                Img(new Rect(r.x + 2, r.y + 2, r.width, r.height), Tex.Star, new Color(0, 0, 0, 0.6f));
                bool on = i < stars;
                Img(r, Tex.Star, on ? new Color(1f, 0.95f, 0.75f, blinkA) : new Color(1, 1, 1, 0.18f));
            }

            // Улица / район
            var city = gm.City;
            if (city != null)
            {
                Vector3 pos = gm.FocusPoint;
                string street = city.StreetNameAt(pos);
                string district = city.DistrictAt(pos);
                Text(new Rect(VW - 940, RefH - 120, 900, 54), street, sStreet, Color.white, 3f);
                Text(new Rect(VW - 940, RefH - 66, 900, 34), district, sDistrict, Teal, 2f);
            }

            // Машина
            var vc = p.CurrentVehicle;
            if (vc != null)
            {
                int kmh = Mathf.RoundToInt(vc.Speed * 3.6f);
                Text(new Rect(VW - 440, RefH - 230, 400, 70), kmh + " км/год", sMoney, Color.white, 3f);
                Text(new Rect(VW - 640, RefH - 168, 600, 34), vc.ModelName + (vc.IsPolice ? "   [E] сирена" : ""), sDistrict, Dim, 2f);
                if (vc.Health < 300f) Text(new Rect(VW - 640, RefH - 290, 600, 34), "Авто пошкоджене!", sDistrict, new Color(1f, 0.5f, 0.3f), 2f);
            }
            else if (p.NearbyVehicle != null && gm.State == GameState.Playing)
            {
                Text(new Rect(VW * 0.5f - 400, RefH - 190, 800, 40), (p.NearbyVehicle.Driver == DriverType.AI ? "[F]  Викинути водія з  «" : "[F]  Сісти в  «") + p.NearbyVehicle.ModelName + "»", sCenter, Color.white, 2f);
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

        void DrawMinimap(GameManager gm, PlayerController p)
        {
            var mm = gm.Minimap;
            if (mm == null || mm.MiniRT == null) return;
            Rect r = new Rect(40, RefH - 40 - 24 - 230, 360, 230);
            Box(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), new Color(0, 0, 0, 0.65f));
            GUI.DrawTexture(r, mm.MiniRT, ScaleMode.ScaleAndCrop);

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
                Box(hr, new Color(0, 0, 0, 0.6f));
                Box(new Rect(hr.x, hr.y, 6, hr.height), Teal);
                Text(new Rect(hr.x + 22, hr.y + 14, hr.width - 34, hr.height - 20), help, sNotify, Color.white, 0f);
                y += 176;
            }

            float age = Time.unscaledTime - notifyTime;
            if (!string.IsNullOrEmpty(notifyText) && age < 5f)
            {
                float a = Mathf.Clamp01((5f - age) / 0.6f);
                float h = sNotify.CalcHeight(new GUIContent(notifyText), 500) + 32;
                Rect nr = new Rect(40, y, 560, h);
                Box(nr, new Color(0, 0, 0, 0.65f * a));
                Box(new Rect(nr.x, nr.y, 6, nr.height), new Color(Pink.r, Pink.g, Pink.b, a));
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
            Text(new Rect(0, RefH * 0.5f - 90, VW, 180), bigText, sBig, bigColor, 4f, a);
        }

        // ------------------------------------------------------------ Map

        void DrawMap()
        {
            var gm = GameManager.I;
            var mm = gm.Minimap;
            if (mm == null || mm.FullMapRT == null) return;
            Box(new Rect(0, 0, VW, RefH), new Color(0.05f, 0.03f, 0.08f, 0.92f));
            float size = RefH - 120;
            Rect r = new Rect(VW * 0.5f - size * 0.5f, 60, size, size);
            Box(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), Pink);
            GUI.DrawTexture(r, mm.FullMapRT);

            var map = gm.City.Map;
            foreach (var d in map.districts)
            {
                Vector2 v = mm.WorldToFullMap(new Vector3(d.x, 0, d.z));
                Text(new Rect(r.x + v.x * size - 120, r.y + v.y * size - 15, 240, 30), d.name.ToUpper(), sMapLabel, new Color(1f, 1f, 1f, 0.85f), 2f);
            }
            foreach (var l in map.landmarks)
            {
                if (l.type == "plaza") continue;
                Vector2 v = mm.WorldToFullMap(new Vector3(l.x, 0, l.z));
                float px = r.x + v.x * size, py = r.y + v.y * size;
                Img(new Rect(px - 6, py - 6, 12, 12), Tex.Circle, Pink);
                Text(new Rect(px - 150, py + 4, 300, 24), l.name, sMapLabel, new Color(1f, 0.85f, 0.9f), 1.5f);
            }

            var p = gm.Player;
            Vector2 pv = mm.WorldToFullMap(gm.FocusPoint);
            RotatedImg(new Rect(r.x + pv.x * size - 14, r.y + pv.y * size - 14, 28, 28), Tex.Arrow, Teal, p.Yaw);

            var ws = gm.Wanted;
            if (ws != null)
                foreach (var u in ws.Units)
                {
                    if (u == null) continue;
                    Vector2 v = mm.WorldToFullMap(u.transform.position);
                    Img(new Rect(r.x + v.x * size - 5, r.y + v.y * size - 5, 10, 10), Tex.Circle, new Color(0.3f, 0.5f, 1f));
                }

            Text(new Rect(r.x, r.yMax + 8, size, 40), "КАРТА ЖИТОМИРА   ·   M / Esc — закрити", CenterMid(sSmall), Dim, 1f);
        }
    }
}
