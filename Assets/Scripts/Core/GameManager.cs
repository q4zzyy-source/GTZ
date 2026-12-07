using System.Collections;
using UnityEngine;

namespace GTZ
{
    public enum GameState { Loading, MainMenu, Playing, Paused, Dead }

    /// <summary>
    /// Точка входа. Создаётся автоматически при старте любой сцены (RuntimeInitializeOnLoadMethod),
    /// строит город, игрока, камеру, UI и управляет состояниями игры.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I;

        public GameState State { get; private set; }
        public Camera Cam { get; private set; }
        public CameraRig Rig { get; private set; }
        public CityGenerator City { get; private set; }
        public Minimap Minimap { get; private set; }
        public PlayerController Player { get; private set; }
        public WantedSystem Wanted { get; private set; }
        public float PlayTimeSeconds { get; private set; }
        public RoadGraph Graph { get; private set; }
        public TrafficManager Traffic { get; private set; }
        public PedestrianManager Peds { get; private set; }

        VehicleSpawner spawner;
        GameUI ui;
        Light sun;

        public bool HasSave { get { return PlayerPrefs.HasKey("gtz_save_x"); } }

        public Vector3 FocusPoint
        {
            get
            {
                if (Player != null && State != GameState.MainMenu && State != GameState.Loading) return Player.transform.position;
                return Cam != null ? Cam.transform.position : Vector3.zero;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Compat.FindAny<GameManager>() == null)
                new GameObject("GTZ_Game").AddComponent<GameManager>();
        }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            State = GameState.Loading;
        }

        IEnumerator Start()
        {
            SetupEnvironment();
            SetupCamera();
            ui = gameObject.AddComponent<GameUI>();
            City = gameObject.AddComponent<CityGenerator>();
            Wanted = gameObject.AddComponent<WantedSystem>();
            spawner = gameObject.AddComponent<VehicleSpawner>();
            yield return null;

            yield return StartCoroutine(City.Generate());
            City.Status = "Дорожній граф";
            Graph = RoadGraph.Build(City.Segs);
            yield return null;
            City.Status = "Світлофори";
            TrafficLight.BuildAll(Graph, null);
            Traffic = gameObject.AddComponent<TrafficManager>();
            Traffic.Init(Graph);
            Peds = gameObject.AddComponent<PedestrianManager>();
            Peds.Init(Graph);
            yield return null;
            City.Status = "Паркування";
            spawner.Graph = Graph;
            spawner.SpawnParked(City);
            CreatePlayer();
            Minimap = gameObject.AddComponent<Minimap>();
            Minimap.Init(City);
            yield return null;
            EnterMainMenu();
        }

        // ------------------------------------------------------------ setup

        void SetupEnvironment()
        {
            // Убираем стандартный свет/камеру сцены — всё создаём сами.
            foreach (var l in Compat.FindAll<Light>()) if (l.type == LightType.Directional) Destroy(l.gameObject);
            foreach (var c in Compat.FindAll<Camera>()) Destroy(c.gameObject);

            var sunGo = new GameObject("Sun");
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            // тёплое «курортное» солнце низко над морем
            sun.color = new Color(1f, 0.86f, 0.7f);
            sun.intensity = 1.32f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sunGo.transform.rotation = Quaternion.Euler(30f, -60f, 0f);
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.6f, 0.6f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.7f, 0.56f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.2f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.93f, 0.72f, 0.72f);
            RenderSettings.fogStartDistance = 180f;
            RenderSettings.fogEndDistance = 900f;

            var skyRes = Resources.Load<Material>("GTZ/Sky");
            Material sky = skyRes != null ? new Material(skyRes) : (RenderSettings.skybox != null ? new Material(RenderSettings.skybox) : null);
            if (sky == null)
            {
                var sh = Shader.Find("Skybox/Procedural");
                if (sh != null) sky = new Material(sh);
            }
            if (sky != null)
            {
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.66f, 0.45f, 0.66f));
                if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.55f, 0.45f, 0.45f));
                if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 1.35f);
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.25f);
                if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.06f);
                RenderSettings.skybox = sky;
            }

            QualitySettings.shadowDistance = 220f;
            QualitySettings.shadowCascades = 4;
            int q = PlayerPrefs.GetInt("gtz_quality", -1);
            if (q >= 0 && q < QualitySettings.names.Length) QualitySettings.SetQualityLevel(q, true);
        }

        void SetupCamera()
        {
            var go = new GameObject("MainCamera");
            go.tag = "MainCamera";
            Cam = go.AddComponent<Camera>();
            Cam.nearClipPlane = 0.2f;
            Cam.farClipPlane = 1600f;
            Cam.fieldOfView = 60f;
            go.AddComponent<AudioListener>();
            Rig = go.AddComponent<CameraRig>();
            go.AddComponent<PostFX>();
            go.transform.position = new Vector3(0, 150, -300);
        }

        void CreatePlayer()
        {
            var go = new GameObject("Player");
            go.transform.position = City.SpawnPoint;
            go.AddComponent<CharacterController>();
            Player = go.AddComponent<PlayerController>();
            Player.SetVisible(false);
        }

        // ------------------------------------------------------------ states

        public void EnterMainMenu()
        {
            Time.timeScale = 1f;
            State = GameState.MainMenu;
            if (Wanted != null) { Wanted.Clear(true); Wanted.DespawnAll(); }
            if (Traffic != null) Traffic.DespawnAll();
            if (Peds != null) Peds.DespawnAll();
            if (Player != null)
            {
                if (Player.CurrentVehicle != null) Player.ExitVehicle();
                Player.SetVisible(false);
            }
            ui.ResetMenu();
        }

        public void StartNewGame()
        {
            Player.Money = 500;
            Player.Health = Player.MaxHealth;
            Player.Teleport(City.SpawnPoint, 215f);
            PlayTimeSeconds = 0f;
            BeginPlay();
            ui.Notify("Ласкаво просимо до міста " + (City != null && City.Map != null ? City.Map.city : "") + "! Знайди авто поруч і натисни F.");
            ui.ShowHelp(14f);
        }

        public void ContinueGame()
        {
            if (!HasSave) { StartNewGame(); return; }
            Player.Money = PlayerPrefs.GetInt("gtz_save_money", 500);
            Player.Health = Player.MaxHealth;
            var pos = new Vector3(PlayerPrefs.GetFloat("gtz_save_x"), 0f, PlayerPrefs.GetFloat("gtz_save_z"));
            Player.Teleport(pos, PlayerPrefs.GetFloat("gtz_save_yaw", 0f));
            PlayTimeSeconds = PlayerPrefs.GetFloat("gtz_save_time", 0f);
            BeginPlay();
            ui.Notify("Гру завантажено");
        }

        void BeginPlay()
        {
            Time.timeScale = 1f;
            State = GameState.Playing;
            Player.SetVisible(true);
            Rig.SnapBehindPlayer();
        }

        public void SaveGame()
        {
            Vector3 p = Player.transform.position;
            PlayerPrefs.SetFloat("gtz_save_x", p.x);
            PlayerPrefs.SetFloat("gtz_save_z", p.z);
            PlayerPrefs.SetFloat("gtz_save_yaw", Player.Yaw);
            PlayerPrefs.SetInt("gtz_save_money", Player.Money);
            PlayerPrefs.SetFloat("gtz_save_time", PlayTimeSeconds);
            PlayerPrefs.Save();
            ui.Notify("Гру збережено");
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            State = GameState.Paused;
            Time.timeScale = 0f;
            ui.OpenPause();
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            State = GameState.Playing;
            Time.timeScale = 1f;
            resumeFrame = Time.frameCount;
        }

        int resumeFrame = -1;

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void OnPlayerBusted()
        {
            if (State != GameState.Playing) return;
            StartCoroutine(DeathRoutine("ВАС ЗААРЕШТОВАНО", new Color(0.4f, 0.6f, 1f), City.PoliceStationPoint, 0.15f, "Штраф"));
        }

        public void OnPlayerWasted()
        {
            if (State != GameState.Playing) return;
            StartCoroutine(DeathRoutine("ВИ ЗАГИНУЛИ", new Color(1f, 0.25f, 0.25f), City.HospitalPoint, 0.1f, "Рахунок з лікарні"));
        }

        IEnumerator DeathRoutine(string text, Color color, Vector3 respawn, float moneyPenalty, string penaltyName)
        {
            State = GameState.Dead;
            Time.timeScale = 0.35f;
            ui.ShowBigText(text, color);
            yield return new WaitForSecondsRealtime(3.5f);
            int fee = Mathf.Max(Mathf.Min(Player.Money, 100), Mathf.RoundToInt(Player.Money * moneyPenalty));
            Player.Money -= fee;
            Player.Health = Player.MaxHealth;
            Player.Teleport(respawn, 180f);
            Wanted.Clear(true);
            Wanted.DespawnAll();
            Time.timeScale = 1f;
            State = GameState.Playing;
            Rig.SnapBehindPlayer();
            ui.HideBigText();
            ui.Notify(penaltyName + ": -₴" + fee);
        }

        // ------------------------------------------------------------ loop

        void Update()
        {
            if (State == GameState.Playing)
            {
                PlayTimeSeconds += Time.deltaTime;
                if (Input.GetKeyDown(KeyCode.Escape) && Time.frameCount == resumeFrame) { }
                else if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (ui.MapOpen) ui.MapOpen = false;
                    else Pause();
                }
                else if (Input.GetKeyDown(KeyCode.M)) ui.MapOpen = !ui.MapOpen;
                else if (Input.GetKeyDown(KeyCode.H)) ui.ToggleHelp();
                else if (Input.GetKeyDown(KeyCode.F1)) Wanted.DebugAddStar();
                else if (Input.GetKeyDown(KeyCode.F2)) Wanted.Clear(false);
            }

            bool lockCursor = State == GameState.Playing && !ui.MapOpen;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
        }

        void OnApplicationQuit()
        {
            if (State == GameState.Playing || State == GameState.Paused) SaveGame();
        }
    }
}
