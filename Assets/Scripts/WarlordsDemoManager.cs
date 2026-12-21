using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

public class WarlordsDemoManager : MonoBehaviour
{
    [Header("Opsiyonel Hazır 3D Prefablar (Asset Store / Mixamo)")]
    public GameObject customInfantryPrefab;
    public GameObject customArcherPrefab;
    public GameObject customCavalryPrefab;

    private LocalAuthoritativeServer server;
    private readonly Tile[,] grid = new Tile[10, 10];
    private readonly Dictionary<string, UnitView> unitViews = new Dictionary<string, UnitView>();
    private readonly Dictionary<string, int> lastKnownHp = new Dictionary<string, int>();
    private BattleUnitData selectedUnit;

    // Gladyatör arenası seyirci animasyonu için
    private struct SpectatorData
    {
        public Transform transform;
        public Transform leftArm;
        public Transform rightArm;
        public float baseY;
        public float phase;
        public float speed;
        public float amp;
        public bool isCheering;
    }
    private readonly List<SpectatorData> spectators = new List<SpectatorData>();

    private GameObject lobbyPanel;
    private GameObject draftPanel;
    private GameObject battlePanel;
    private GameObject endPanel;

    private Text lobbyStatsText;
    private Text lobbyStatusMsg;
    private Button unlockArcherBtn;
    private Button unlockCavalryBtn;

    // Lobide sırayla karakter seçme (Draft) değişkenleri
    private const int MAX_UNITS_PER_TEAM = 4;
    private bool draftVsAI = true;
    private string currentDraftPlayer = "player_1";
    private readonly List<string> p1Draft = new List<string>();
    private readonly List<string> p2Draft = new List<string>();
    private Text draftTitleText;
    private Text draftTurnText;
    private Text draftP1ListText;
    private Text draftP2ListText;
    private Button pickInfantryBtn;
    private Button pickArcherBtn;
    private Button pickCavalryBtn;
    private Button startDraftedMatchBtn;

    private Text turnText;
    private Text roundText;
    private Text timerText;
    private Text unitInfoText;
    private Button endTurnBtn;
    private Button surrenderBtn;
    private Text endTitleText;
    private Text endSummaryText;

    private Camera mainCam;
    private Vector3 targetCamPos;
    private Quaternion targetCamRot;
    private Vector3 pendingCamPos;
    private Quaternion pendingCamRot;
    private float camSwitchDelayTimer = 0f;
    private bool hasPendingCamSwitch = false;
    private const float CAMERA_SWITCH_DELAY = 2f;

    // Daha büyük, heybetli harita ölçeği
    private const float TILE_SPACING = 1.6f;
    private const float BOARD_MAX = 9 * TILE_SPACING;
    private const float BOARD_CENTER = BOARD_MAX * 0.5f;

    // Dengeli yakınlık: Tüm 10x10 tahta ekrana sığar, birlikler daha net görünür
    private static readonly Vector3 P1_CAM_POS = new Vector3(-4.0f, 13.6f, -4.0f);
    private static readonly Quaternion P1_CAM_ROT = Quaternion.Euler(41f, 45f, 0f);
    private static readonly Vector3 P2_CAM_POS = new Vector3(BOARD_MAX + 4.0f, 13.6f, BOARD_MAX + 4.0f);
    private static readonly Quaternion P2_CAM_ROT = Quaternion.Euler(41f, 225f, 0f);

    private void Awake()
    {
        server = gameObject.AddComponent<LocalAuthoritativeServer>();
        server.OnStateUpdated += SyncVisualsWithServerState;
        server.OnAttackVisual += HandleAttackVisual;
        server.OnServerNotification += msg => { if (lobbyStatusMsg != null) lobbyStatusMsg.text = msg; };

        SetupCameraAndAtmosphere();
        EnsureEventSystem();
        Build10x10BoardAndArena();
        BuildUI();
    }

    private void Start()
    {
        ShowLobby();
    }

    private void SetupCameraAndAtmosphere()
    {
        mainCam = Camera.main;
        if (mainCam == null)
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            mainCam = camObj.AddComponent<Camera>();
        }

        mainCam.fieldOfView = 52f;
        targetCamPos = P1_CAM_POS;
        targetCamRot = P1_CAM_ROT;
        mainCam.transform.position = targetCamPos;
        mainCam.transform.rotation = targetCamRot;
        mainCam.backgroundColor = new Color(0.14f, 0.17f, 0.23f);
        mainCam.clearFlags = CameraClearFlags.SolidColor;

        Light dirLight = FindAnyObjectByType<Light>();
        if (dirLight == null)
        {
            GameObject lightObj = new GameObject("Directional Light");
            dirLight = lightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
        }
        dirLight.intensity = 1.35f;
        dirLight.color = new Color(1f, 0.90f, 0.76f); // Altın saat gün ışığı
        dirLight.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
        dirLight.shadows = LightShadows.Soft;

        RenderSettings.ambientLight = new Color(0.38f, 0.40f, 0.46f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.14f, 0.17f, 0.23f);
        RenderSettings.fogDensity = 0.011f;
    }

    private void SetCameraForPlayer(bool isPlayerTwoView, bool immediate = false)
    {
        Vector3 desiredPos = isPlayerTwoView ? P2_CAM_POS : P1_CAM_POS;
        Quaternion desiredRot = isPlayerTwoView ? P2_CAM_ROT : P1_CAM_ROT;

        if (immediate)
        {
            hasPendingCamSwitch = false;
            camSwitchDelayTimer = 0f;
            targetCamPos = desiredPos;
            targetCamRot = desiredRot;
            return;
        }

        if (desiredPos != targetCamPos || desiredRot != targetCamRot)
        {
            if (!hasPendingCamSwitch || desiredPos != pendingCamPos || desiredRot != pendingCamRot)
            {
                pendingCamPos = desiredPos;
                pendingCamRot = desiredRot;
                camSwitchDelayTimer = CAMERA_SWITCH_DELAY;
                hasPendingCamSwitch = true;
            }
        }
        else
        {
            hasPendingCamSwitch = false;
        }
    }

    private void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    private void Build10x10BoardAndArena()
    {
        GameObject boardParent = new GameObject("Arena_Environment");

        // Geniş Dış Kale Avlusu Zemini
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "CourtyardFloor";
        ground.transform.SetParent(boardParent.transform, false);
        ground.transform.position = new Vector3(BOARD_CENTER, -0.45f, BOARD_CENTER);
        ground.transform.localScale = new Vector3(54f, 0.5f, 54f);
        Destroy(ground.GetComponent<Collider>());
        ground.GetComponent<MeshRenderer>().material = Tile.CreateURPCompatibleMaterial(new Color(0.22f, 0.21f, 0.19f));

        // İç Yükseltilmiş Taş Platform
        GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plinth.name = "ArenaPlinth";
        plinth.transform.SetParent(boardParent.transform, false);
        plinth.transform.position = new Vector3(BOARD_CENTER, -0.18f, BOARD_CENTER);
        plinth.transform.localScale = new Vector3(BOARD_MAX + 2.8f, 0.3f, BOARD_MAX + 2.8f);
        Destroy(plinth.GetComponent<Collider>());
        plinth.GetComponent<MeshRenderer>().material = Tile.CreateURPCompatibleMaterial(new Color(0.32f, 0.30f, 0.27f));

        Material stoneMat = Tile.CreateURPCompatibleMaterial(new Color(0.34f, 0.32f, 0.29f));
        Material darkStoneMat = Tile.CreateURPCompatibleMaterial(new Color(0.25f, 0.24f, 0.22f));
        Material goldTrimMat = Tile.CreateURPCompatibleMaterial(new Color(0.85f, 0.68f, 0.25f));
        Material fireMat = Tile.CreateURPCompatibleMaterial(new Color(1f, 0.52f, 0.12f));
        Material blueBannerMat = Tile.CreateURPCompatibleMaterial(new Color(0.18f, 0.45f, 0.85f));
        Material redBannerMat = Tile.CreateURPCompatibleMaterial(new Color(0.85f, 0.20f, 0.18f));

        float min = -1.45f;
        float max = BOARD_MAX + 1.45f;
        float mid = (min + max) * 0.5f;
        float len = max - min + 1.0f;

        // Çevre Surları
        CreateArenaWall(boardParent.transform, new Vector3(mid, 0.2f, min), new Vector3(len, 0.9f, 0.7f), stoneMat);
        CreateArenaWall(boardParent.transform, new Vector3(mid, 0.2f, max), new Vector3(len, 0.9f, 0.7f), stoneMat);
        CreateArenaWall(boardParent.transform, new Vector3(min, 0.2f, mid), new Vector3(0.7f, 0.9f, len), stoneMat);
        CreateArenaWall(boardParent.transform, new Vector3(max, 0.2f, mid), new Vector3(0.7f, 0.9f, len), stoneMat);

        // Burç Dişleri (Crenellations)
        for (int i = 0; i < 10; i++)
        {
            float p = i * TILE_SPACING;
            CreateArenaWall(boardParent.transform, new Vector3(p, 0.78f, min), new Vector3(0.65f, 0.35f, 0.78f), darkStoneMat);
            CreateArenaWall(boardParent.transform, new Vector3(p, 0.78f, max), new Vector3(0.65f, 0.35f, 0.78f), darkStoneMat);
            CreateArenaWall(boardParent.transform, new Vector3(min, 0.78f, p), new Vector3(0.78f, 0.35f, 0.65f), darkStoneMat);
            CreateArenaWall(boardParent.transform, new Vector3(max, 0.78f, p), new Vector3(0.78f, 0.35f, 0.65f), darkStoneMat);
        }

        // 4 Köşe Kulesi + Meşale (Sıcak Nokta Işıklı)
        Vector3[] corners =
        {
            new Vector3(min, 0f, min),
            new Vector3(max, 0f, min),
            new Vector3(min, 0f, max),
            new Vector3(max, 0f, max)
        };
        foreach (var c in corners)
        {
            CreateArenaWall(boardParent.transform, c + Vector3.up * 0.85f, new Vector3(1.5f, 2.2f, 1.5f), stoneMat);
            CreateArenaWall(boardParent.transform, c + Vector3.up * 2.0f, new Vector3(1.68f, 0.22f, 1.68f), goldTrimMat);

            GameObject flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flame.transform.SetParent(boardParent.transform, false);
            flame.transform.position = c + Vector3.up * 2.45f;
            flame.transform.localScale = new Vector3(0.55f, 0.75f, 0.55f);
            Destroy(flame.GetComponent<Collider>());
            flame.GetComponent<MeshRenderer>().material = fireMat;

            GameObject lightObj = new GameObject("TorchLight");
            lightObj.transform.SetParent(boardParent.transform, false);
            lightObj.transform.position = c + Vector3.up * 2.9f;
            Light pt = lightObj.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1f, 0.62f, 0.22f);
            pt.range = 15f;
            pt.intensity = 2.6f;
        }

        // Takım Sancakları (Mavi Takım ve Kırmızı Takım arkası)
        CreateBanner(boardParent.transform, new Vector3(2.5f * TILE_SPACING, 0f, min - 0.8f), blueBannerMat, goldTrimMat);
        CreateBanner(boardParent.transform, new Vector3(6.5f * TILE_SPACING, 0f, min - 0.8f), blueBannerMat, goldTrimMat);
        CreateBanner(boardParent.transform, new Vector3(2.5f * TILE_SPACING, 0f, max + 0.8f), redBannerMat, goldTrimMat);
        CreateBanner(boardParent.transform, new Vector3(6.5f * TILE_SPACING, 0f, max + 0.8f), redBannerMat, goldTrimMat);

        // Gladyatör Arenası Tribünleri ve Gelişmiş Seyirci Kalabalığı
        BuildColosseumStandsAndCrowd(boardParent.transform, min, max, mid, stoneMat, darkStoneMat);

        // 10x10 Daha Büyük Savaş Karoları
        Color lightCol = new Color(0.76f, 0.70f, 0.58f);
        Color darkCol = new Color(0.52f, 0.46f, 0.37f);
        var defaultObstacles = new HashSet<(int, int)> { (4, 4), (5, 5), (2, 5), (7, 4) };

        for (int x = 0; x < 10; x++)
        {
            for (int y = 0; y < 10; y++)
            {
                GameObject tileObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tileObj.transform.SetParent(boardParent.transform, false);
                tileObj.transform.position = GridToWorld(x, y);
                tileObj.transform.localScale = new Vector3(1.5f, 0.22f, 1.5f);

                Tile tile = tileObj.AddComponent<Tile>();
                tile.Initialize(x, y, (x + y) % 2 == 0 ? lightCol : darkCol, defaultObstacles.Contains((x, y)));
                grid[x, y] = tile;
            }
        }
    }

    private void BuildColosseumStandsAndCrowd(Transform parent, float min, float max, float mid, Material stoneMat, Material darkStoneMat)
    {
        spectators.Clear();
        GameObject crowdRoot = new GameObject("Colosseum_Crowd");
        crowdRoot.transform.SetParent(parent, false);

        Material skinMat = Tile.CreateURPCompatibleMaterial(new Color(0.84f, 0.68f, 0.54f));
        Material[] tunicMats =
        {
            Tile.CreateURPCompatibleMaterial(new Color(0.68f, 0.22f, 0.18f)), // Koyu Kırmızı
            Tile.CreateURPCompatibleMaterial(new Color(0.22f, 0.36f, 0.58f)), // Mavi Tunik
            Tile.CreateURPCompatibleMaterial(new Color(0.72f, 0.58f, 0.32f)), // Hardal / Kum
            Tile.CreateURPCompatibleMaterial(new Color(0.32f, 0.48f, 0.28f)), // Zeytin Yeşili
            Tile.CreateURPCompatibleMaterial(new Color(0.56f, 0.48f, 0.40f)), // Bej / Keten
            Tile.CreateURPCompatibleMaterial(new Color(0.45f, 0.24f, 0.42f))  // Soylu Mor
        };

        // 3 kademeli tribün (alçaktan yükseğe)
        for (int tier = 0; tier < 3; tier++)
        {
            float distOffset = 2.65f + tier * 1.45f;
            float tierHeight = 0.85f + tier * 0.95f;
            float tierTopY = tierHeight * 0.5f + 0.1f;
            float sideLen = (max - min) + distOffset * 2f + 1.4f;
            Material tierMat = (tier % 2 == 0) ? stoneMat : darkStoneMat;

            // 4 kenar taş oturma basamağı
            CreateArenaWall(crowdRoot.transform, new Vector3(mid, tierHeight * 0.5f - 0.15f, min - distOffset), new Vector3(sideLen, tierHeight, 1.35f), tierMat);
            CreateArenaWall(crowdRoot.transform, new Vector3(mid, tierHeight * 0.5f - 0.15f, max + distOffset), new Vector3(sideLen, tierHeight, 1.35f), tierMat);
            CreateArenaWall(crowdRoot.transform, new Vector3(min - distOffset, tierHeight * 0.5f - 0.15f, mid), new Vector3(1.35f, tierHeight, sideLen), tierMat);
            CreateArenaWall(crowdRoot.transform, new Vector3(max + distOffset, tierHeight * 0.5f - 0.15f, mid), new Vector3(1.35f, tierHeight, sideLen), tierMat);

            // Basamak üstüne seyircileri yerleştir
            int countPerSide = 14 + tier * 3;
            float spanStart = min - distOffset + 0.9f;
            float spanEnd = max + distOffset - 0.9f;
            float step = (spanEnd - spanStart) / countPerSide;

            for (int i = 0; i <= countPerSide; i++)
            {
                float posAlong = spanStart + i * step;

                // Güney (Mavi takım arkası)
                if (Random.value > 0.12f)
                    SpawnSpectator(crowdRoot.transform, new Vector3(posAlong + Random.Range(-0.18f, 0.18f), tierTopY + tierHeight * 0.5f - 0.25f, min - distOffset), tunicMats, skinMat);
                // Kuzey (Kırmızı takım arkası)
                if (Random.value > 0.12f)
                    SpawnSpectator(crowdRoot.transform, new Vector3(posAlong + Random.Range(-0.18f, 0.18f), tierTopY + tierHeight * 0.5f - 0.25f, max + distOffset), tunicMats, skinMat);
                // Batı
                if (Random.value > 0.12f)
                    SpawnSpectator(crowdRoot.transform, new Vector3(min - distOffset, tierTopY + tierHeight * 0.5f - 0.25f, posAlong + Random.Range(-0.18f, 0.18f)), tunicMats, skinMat);
                // Doğu
                if (Random.value > 0.12f)
                    SpawnSpectator(crowdRoot.transform, new Vector3(max + distOffset, tierTopY + tierHeight * 0.5f - 0.25f, posAlong + Random.Range(-0.18f, 0.18f)), tunicMats, skinMat);
            }
        }
    }

    private void SpawnSpectator(Transform parent, Vector3 basePos, Material[] tunicMats, Material skinMat)
    {
        GameObject spec = new GameObject("Spectator");
        spec.transform.SetParent(parent, false);
        spec.transform.position = basePos;

        // Arenanın merkezine doğru baksın
        Vector3 lookTarget = new Vector3(BOARD_CENTER, basePos.y, BOARD_CENTER);
        spec.transform.LookAt(lookTarget);

        float scaleH = Random.Range(0.88f, 1.15f);
        spec.transform.localScale = new Vector3(1f, scaleH, 1f);

        Material clothMat = tunicMats[Random.Range(0, tunicMats.Length)];
        Material darkMat = Tile.CreateURPCompatibleMaterial(new Color(0.18f, 0.14f, 0.11f));
        Material hairMat = Tile.CreateURPCompatibleMaterial(
            Random.value > 0.5f ? new Color(0.16f, 0.11f, 0.08f) : new Color(0.36f, 0.24f, 0.14f)
        );
        Material goldMat = Tile.CreateURPCompatibleMaterial(new Color(0.85f, 0.68f, 0.25f));

        // Bacaklar / Alt Kısım
        GameObject legs = GameObject.CreatePrimitive(PrimitiveType.Cube);
        legs.transform.SetParent(spec.transform, false);
        legs.transform.localPosition = new Vector3(0f, 0.18f, 0.04f);
        legs.transform.localScale = new Vector3(0.34f, 0.36f, 0.28f);
        Destroy(legs.GetComponent<Collider>());
        legs.GetComponent<MeshRenderer>().material = darkMat;

        // Gövde (Tunik)
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.transform.SetParent(spec.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.56f, 0f);
        body.transform.localScale = new Vector3(0.42f, 0.48f, 0.26f);
        Destroy(body.GetComponent<Collider>());
        body.GetComponent<MeshRenderer>().material = clothMat;

        // Omuz / Pelerin Detayı
        GameObject shoulders = GameObject.CreatePrimitive(PrimitiveType.Cube);
        shoulders.transform.SetParent(spec.transform, false);
        shoulders.transform.localPosition = new Vector3(0f, 0.78f, -0.02f);
        shoulders.transform.localScale = new Vector3(0.50f, 0.14f, 0.30f);
        Destroy(shoulders.GetComponent<Collider>());
        shoulders.GetComponent<MeshRenderer>().material = clothMat;

        // Kemer
        GameObject belt = GameObject.CreatePrimitive(PrimitiveType.Cube);
        belt.transform.SetParent(spec.transform, false);
        belt.transform.localPosition = new Vector3(0f, 0.38f, 0f);
        belt.transform.localScale = new Vector3(0.44f, 0.07f, 0.28f);
        Destroy(belt.GetComponent<Collider>());
        belt.GetComponent<MeshRenderer>().material = darkMat;

        // Baş
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.transform.SetParent(spec.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.02f, 0f);
        head.transform.localScale = Vector3.one * 0.28f;
        Destroy(head.GetComponent<Collider>());
        head.GetComponent<MeshRenderer>().material = skinMat;

        // Saç / Kukuleta / Şapka
        GameObject hair = GameObject.CreatePrimitive(PrimitiveType.Cube);
        hair.transform.SetParent(spec.transform, false);
        hair.transform.localPosition = new Vector3(0f, 1.12f, -0.02f);
        hair.transform.localScale = new Vector3(0.28f, 0.12f, 0.28f);
        Destroy(hair.GetComponent<Collider>());
        hair.GetComponent<MeshRenderer>().material = (Random.value > 0.35f) ? hairMat : clothMat;

        // Sol ve Sağ Kol (Tezahürat için omuzdan dönen pivotlu)
        Transform leftArm = CreateSpectatorArm(spec.transform, new Vector3(-0.27f, 0.75f, 0f), clothMat, skinMat);
        Transform rightArm = CreateSpectatorArm(spec.transform, new Vector3(0.27f, 0.75f, 0f), clothMat, skinMat);

        // Bazı seyircilerin eline küçük takım bayrağı/flaması ver
        if (Random.value > 0.80f)
        {
            GameObject flagPole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            flagPole.transform.SetParent(rightArm, false);
            flagPole.transform.localPosition = new Vector3(0f, 0.48f, 0.05f);
            flagPole.transform.localScale = new Vector3(0.03f, 0.35f, 0.03f);
            Destroy(flagPole.GetComponent<Collider>());
            flagPole.GetComponent<MeshRenderer>().material = goldMat;

            GameObject flagCloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flagCloth.transform.SetParent(flagPole.transform, false);
            flagCloth.transform.localPosition = new Vector3(0f, 0.65f, 2.2f);
            flagCloth.transform.localScale = new Vector3(0.6f, 0.5f, 4.5f);
            Destroy(flagCloth.GetComponent<Collider>());
            flagCloth.GetComponent<MeshRenderer>().material = clothMat;
        }

        spectators.Add(new SpectatorData
        {
            transform = spec.transform,
            leftArm = leftArm,
            rightArm = rightArm,
            baseY = basePos.y,
            phase = Random.Range(0f, Mathf.PI * 2f),
            speed = Random.Range(2.8f, 5.2f),
            amp = Random.Range(0.03f, 0.10f),
            isCheering = Random.value > 0.35f
        });
    }

    private Transform CreateSpectatorArm(Transform parent, Vector3 shoulderLocalPos, Material sleeveMat, Material skinMat)
    {
        GameObject pivot = new GameObject("ArmPivot");
        pivot.transform.SetParent(parent, false);
        pivot.transform.localPosition = shoulderLocalPos;

        GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        arm.transform.SetParent(pivot.transform, false);
        arm.transform.localPosition = new Vector3(0f, 0.16f, 0f);
        arm.transform.localScale = new Vector3(0.11f, 0.34f, 0.11f);
        Destroy(arm.GetComponent<Collider>());
        arm.GetComponent<MeshRenderer>().material = sleeveMat;

        GameObject hand = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        hand.transform.SetParent(pivot.transform, false);
        hand.transform.localPosition = new Vector3(0f, 0.35f, 0f);
        hand.transform.localScale = Vector3.one * 0.11f;
        Destroy(hand.GetComponent<Collider>());
        hand.GetComponent<MeshRenderer>().material = skinMat;

        return pivot.transform;
    }

    private void CreateBanner(Transform parent, Vector3 basePos, Material clothMat, Material goldMat)
    {
        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.transform.SetParent(parent, false);
        pole.transform.position = basePos + Vector3.up * 2.1f;
        pole.transform.localScale = new Vector3(0.12f, 2.2f, 0.12f);
        Destroy(pole.GetComponent<Collider>());
        pole.GetComponent<MeshRenderer>().material = goldMat;

        GameObject cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cloth.transform.SetParent(parent, false);
        cloth.transform.position = basePos + Vector3.up * 3.1f + new Vector3(0f, 0f, 0.08f);
        cloth.transform.localScale = new Vector3(0.95f, 1.75f, 0.08f);
        Destroy(cloth.GetComponent<Collider>());
        cloth.GetComponent<MeshRenderer>().material = clothMat;
    }

    private void CreateArenaWall(Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cube);
        w.transform.SetParent(parent, false);
        w.transform.position = pos;
        w.transform.localScale = scale;
        Destroy(w.GetComponent<Collider>());
        w.GetComponent<MeshRenderer>().material = mat;
    }

    private Vector3 GridToWorld(int x, int y) => new Vector3(x * TILE_SPACING, 0f, y * TILE_SPACING);

    // Eski maçtan kalan tüm birlik objelerini ve hasar/can kayıtlarını temizler
    private void ClearAllUnitViews()
    {
        foreach (var view in unitViews.Values)
        {
            if (view != null)
            {
                Destroy(view.gameObject);
            }
        }
        unitViews.Clear();
        lastKnownHp.Clear();
        selectedUnit = null;
        ClearTileHighlights();
    }

    // --- SIRAYLA KARAKTER SEÇİMİ (DRAFT) ---
    private void OpenDraftPanel(bool vsAI)
    {
        ClearAllUnitViews();
        draftVsAI = vsAI;
        p1Draft.Clear();
        p2Draft.Clear();
        currentDraftPlayer = "player_1";

        if (draftVsAI)
        {
            p2Draft.AddRange(new[] { "Infantry", "Infantry", "Archer", "Cavalry" });
        }

        lobbyPanel.SetActive(false);
        draftPanel.SetActive(true);
        RefreshDraftUI();
    }

    private void PickDraftUnit(string unitType)
    {
        bool draftDone = draftVsAI
            ? p1Draft.Count >= MAX_UNITS_PER_TEAM
            : (p1Draft.Count >= MAX_UNITS_PER_TEAM && p2Draft.Count >= MAX_UNITS_PER_TEAM);
        if (draftDone) return;

        if (currentDraftPlayer == "player_1")
        {
            if (p1Draft.Count >= MAX_UNITS_PER_TEAM) return;
            if (draftVsAI && !server.UnlockedUnits.Contains(unitType)) return;
            p1Draft.Add(unitType);

            if (!draftVsAI && p2Draft.Count < MAX_UNITS_PER_TEAM)
                currentDraftPlayer = "player_2";
        }
        else
        {
            if (p2Draft.Count >= MAX_UNITS_PER_TEAM) return;
            p2Draft.Add(unitType);

            if (p1Draft.Count < MAX_UNITS_PER_TEAM)
                currentDraftPlayer = "player_1";
        }

        RefreshDraftUI();
    }

    private void ResetDraft()
    {
        OpenDraftPanel(draftVsAI);
    }

    private void RefreshDraftUI()
    {
        bool allPicked = p1Draft.Count >= MAX_UNITS_PER_TEAM && p2Draft.Count >= MAX_UNITS_PER_TEAM;
        draftTitleText.text = draftVsAI ? "ORDU SEÇİMİ (vs Yapay Zeka)" : "SIRAYLA KARAKTER SEÇİMİ (2 Oyuncu)";

        if (allPicked)
        {
            draftTurnText.text = "TÜM SEÇİMLER TAMAMLANDI! Savaşı başlatabilirsin.";
            draftTurnText.color = new Color(0.95f, 0.82f, 0.28f);
        }
        else if (currentDraftPlayer == "player_1")
        {
            draftTurnText.text = $"SIRA: OYUNCU 1 (Mavi Takım) - {MAX_UNITS_PER_TEAM - p1Draft.Count} seçim kaldı";
            draftTurnText.color = new Color(0.4f, 0.82f, 1f);
        }
        else
        {
            draftTurnText.text = $"SIRA: OYUNCU 2 (Kırmızı Takım) - {MAX_UNITS_PER_TEAM - p2Draft.Count} seçim kaldı";
            draftTurnText.color = new Color(1f, 0.45f, 0.42f);
        }

        draftP1ListText.text = $"MAVİ TAKIM ({p1Draft.Count}/{MAX_UNITS_PER_TEAM}):\n{(p1Draft.Count > 0 ? string.Join(" - ", p1Draft) : "Henüz seçilmedi")}";
        draftP2ListText.text = draftVsAI
            ? $"KIRMIZI TAKIM (AI - Hazır):\n{string.Join(" - ", p2Draft)}"
            : $"KIRMIZI TAKIM ({p2Draft.Count}/{MAX_UNITS_PER_TEAM}):\n{(p2Draft.Count > 0 ? string.Join(" - ", p2Draft) : "Henüz seçilmedi")}";

        bool isP1Turn = !allPicked && currentDraftPlayer == "player_1";
        bool lockArcForP1 = draftVsAI && isP1Turn && !server.UnlockedUnits.Contains("Archer");
        bool lockCavForP1 = draftVsAI && isP1Turn && !server.UnlockedUnits.Contains("Cavalry");

        pickInfantryBtn.interactable = !allPicked;
        pickArcherBtn.interactable = !allPicked && !lockArcForP1;
        pickCavalryBtn.interactable = !allPicked && !lockCavForP1;

        pickArcherBtn.GetComponentInChildren<Text>().text = lockArcForP1
            ? "Archer (Kilitli)"
            : "Archer Seç\n(HP:80 | Atk:30 | Mnz:3)";

        pickCavalryBtn.GetComponentInChildren<Text>().text = lockCavForP1
            ? "Cavalry (Kilitli)"
            : "Cavalry Seç\n(HP:100 | Atk:40 | Hrk:4)";

        startDraftedMatchBtn.interactable = allPicked;
    }

    private void SyncVisualsWithServerState(MatchSnapshot state)
    {
        if (state.status == MatchStatus.InProgress)
        {
            lobbyPanel.SetActive(false);
            draftPanel.SetActive(false);
            endPanel.SetActive(false);
            battlePanel.SetActive(true);

            if (!server.VsAIMode)
            {
                SetCameraForPlayer(state.currentTurnOwnerId == "player_2");
            }
            else
            {
                SetCameraForPlayer(false, true);
            }
        }
        else if (state.status == MatchStatus.Finished)
        {
            hasPendingCamSwitch = false;
            battlePanel.SetActive(false);
            draftPanel.SetActive(false);
            endPanel.SetActive(true);

            if (state.winnerId == "player_1")
            {
                endTitleText.text = server.VsAIMode
                    ? "ZAFER!\nMAVİ TAKIM KAZANDI"
                    : "MAVİ TAKIM KAZANDI! (Oyuncu 1)";
                endTitleText.color = new Color(0.35f, 0.78f, 1f);
            }
            else if (state.winnerId == "player_2")
            {
                endTitleText.text = server.VsAIMode
                    ? "MAĞLUBİYET!\nKIRMIZI TAKIM KAZANDI"
                    : "KIRMIZI TAKIM KAZANDI! (Oyuncu 2)";
                endTitleText.color = new Color(1f, 0.38f, 0.35f);
            }
            else
            {
                endTitleText.text = "BERABERE!";
                endTitleText.color = new Color(1f, 0.85f, 0.25f);
            }

            endSummaryText.text = $"{state.endReason}\nGüncel Altın: {server.PlayerGold}G   |   MMR: {server.PlayerMMR}";
        }

        var activeIds = new HashSet<string>(state.units.Select(u => u.unitId));
        var toRemove = unitViews.Keys.Where(id => !activeIds.Contains(id)).ToList();
        foreach (var id in toRemove)
        {
            unitViews[id].PlayDeathAndDestroy();
            unitViews.Remove(id);
            lastKnownHp.Remove(id);
        }

        foreach (var uData in state.units)
        {
            Vector3 worldPos = GridToWorld(uData.x, uData.y) + new Vector3(0f, 0.11f, 0f);
            if (!unitViews.TryGetValue(uData.unitId, out UnitView view))
            {
                GameObject unitObj = new GameObject($"Unit_{uData.unitId}");
                view = unitObj.AddComponent<UnitView>();
                GameObject prefab = uData.unitType switch
                {
                    "Archer" => customArcherPrefab,
                    "Cavalry" => customCavalryPrefab,
                    _ => customInfantryPrefab
                };
                view.Initialize(uData, worldPos, uData.ownerId == "player_1", prefab);
                unitObj.transform.localScale *= 1.25f;
                unitViews[uData.unitId] = view;
                lastKnownHp[uData.unitId] = uData.currentHp;
            }
            else
            {
                view.MoveTo(worldPos);
                view.UpdateHealth(uData.currentHp, uData.maxHp);
                lastKnownHp[uData.unitId] = uData.currentHp;
            }
        }

        bool isMyTurn = state.currentTurnOwnerId == "player_1";
        turnText.text = isMyTurn ? "SIRA OYUNCU 1'DE (Mavi Ordu)" : (server.VsAIMode ? "RAKİP DÜŞÜNÜYOR (AI)..." : "SIRA OYUNCU 2'DE (Kırmızı Ordu)");
        turnText.color = isMyTurn ? new Color(0.4f, 0.82f, 1f) : new Color(1f, 0.45f, 0.42f);
        roundText.text = $"TUR: {state.roundNumber} / {LocalAuthoritativeServer.MAX_ROUNDS}";
        endTurnBtn.interactable = isMyTurn || !server.VsAIMode;

        ClearTileHighlights();
        selectedUnit = null;
        unitInfoText.text = isMyTurn
            ? "Komut vermek için mavi birliklerinden birine tıkla"
            : (server.VsAIMode ? "Rakip hamle yapıyor..." : "Komut vermek için kırmızı birliklerden birine tıkla");
    }

    private void HandleAttackVisual(string attackerId, string targetId)
    {
        if (unitViews.TryGetValue(attackerId, out var att))
        {
            var attData = server.State.units.FirstOrDefault(u => u.unitId == attackerId);
            int dmg = attData != null ? attData.attackDamage : 30;

            if (unitViews.TryGetValue(targetId, out var tgt))
            {
                att.PlayAttackAnimation(tgt.transform.position, tgt, dmg);
            }
        }
    }

    private void Update()
    {
        // Seyircilerin zıplama ve kol sallama (tezahürat) animasyonu
        float t = Time.time;
        for (int i = 0; i < spectators.Count; i++)
        {
            var s = spectators[i];
            if (s.transform == null) continue;

            Vector3 p = s.transform.position;
            p.y = s.baseY + Mathf.Abs(Mathf.Sin(t * s.speed + s.phase)) * s.amp;
            s.transform.position = p;

            if (s.isCheering)
            {
                float wave = Mathf.Sin(t * s.speed * 1.4f + s.phase) * 24f;
                if (s.leftArm != null)
                    s.leftArm.localRotation = Quaternion.Euler(20f + wave, 0f, 18f);
                if (s.rightArm != null)
                    s.rightArm.localRotation = Quaternion.Euler(20f - wave, 0f, -18f);
            }
            else
            {
                if (s.leftArm != null)
                    s.leftArm.localRotation = Quaternion.Euler(145f, 0f, 8f);
                if (s.rightArm != null)
                    s.rightArm.localRotation = Quaternion.Euler(145f, 0f, -8f);
            }
        }

        if (hasPendingCamSwitch)
        {
            camSwitchDelayTimer -= Time.deltaTime;
            if (camSwitchDelayTimer <= 0f)
            {
                targetCamPos = pendingCamPos;
                targetCamRot = pendingCamRot;
                hasPendingCamSwitch = false;
            }
        }

        if (mainCam != null)
        {
            mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, targetCamPos, Time.deltaTime * 5f);
            mainCam.transform.rotation = Quaternion.Slerp(mainCam.transform.rotation, targetCamRot, Time.deltaTime * 5f);
        }

        if (server.State.status != MatchStatus.InProgress) return;

        timerText.text = $"SÜRE: {Mathf.CeilToInt(server.State.turnTimeRemaining)}s";

        if (IsPointerDown())
        {
            HandleBoardClick();
        }
    }

    private void HandleBoardClick()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Ray ray = mainCam.ScreenPointToRay(GetPointerPos());
        if (!Physics.Raycast(ray, out RaycastHit hit, 100f)) return;

        Tile clickedTile = hit.collider.GetComponent<Tile>();
        if (clickedTile == null) return;

        string activePlayer = server.VsAIMode ? "player_1" : server.State.currentTurnOwnerId;
        if (server.State.currentTurnOwnerId != activePlayer) return;

        var unitOnTile = server.State.units.FirstOrDefault(u => u.x == clickedTile.X && u.y == clickedTile.Y);

        if (unitOnTile != null && unitOnTile.ownerId == activePlayer)
        {
            SelectUnit(unitOnTile);
            return;
        }

        if (selectedUnit != null)
        {
            if (unitOnTile != null && unitOnTile.ownerId != activePlayer)
                server.RequestAttack(activePlayer, selectedUnit.unitId, unitOnTile.unitId);
            else if (unitOnTile == null && !clickedTile.IsObstacle)
                server.RequestMove(activePlayer, selectedUnit.unitId, clickedTile.X, clickedTile.Y);
        }
    }

    private void SelectUnit(BattleUnitData unit)
    {
        ClearTileHighlights();
        selectedUnit = unit;

        grid[unit.x, unit.y].SetVisualState(TileVisualState.Selected);
        unitInfoText.text = $"[{unit.unitType.ToUpper()}]  Can: {unit.currentHp}/{unit.maxHp}  |  Saldırı: {unit.attackDamage}  |  Menzil: {unit.attackRange}";

        foreach (var (mx, my) in server.GetValidMoveTiles(unit))
            grid[mx, my].SetVisualState(TileVisualState.MoveRange);

        foreach (var enemy in server.GetValidAttackTargets(unit))
            grid[enemy.x, enemy.y].SetVisualState(TileVisualState.AttackRange);
    }

    private void ClearTileHighlights()
    {
        for (int x = 0; x < 10; x++)
            for (int y = 0; y < 10; y++)
                if (grid[x, y] != null)
                    grid[x, y].SetVisualState(TileVisualState.Normal);
    }

    private void BuildUI()
    {
        GameObject canvasObj = new GameObject("GameCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        canvasObj.AddComponent<GraphicRaycaster>();

        // 1. LOBİ PANELİ
        lobbyPanel = CreatePanel(canvasObj.transform, new Color(0.07f, 0.09f, 0.13f, 0.95f));
        CreateText(lobbyPanel.transform, "WARLORDS OF THE CRESCENT", new Vector2(0, 225), 36, new Color(0.95f, 0.78f, 0.28f));
        lobbyStatsText = CreateText(lobbyPanel.transform, "", new Vector2(0, 165), 21, Color.white);
        lobbyStatusMsg = CreateText(lobbyPanel.transform, "Ordunu hazırla ve savaşa katıl", new Vector2(0, -190), 19, new Color(0.45f, 0.85f, 1f));

        unlockArcherBtn = CreateButton(lobbyPanel.transform, "Archer Kilidini Aç (100 Altın)", new Vector2(-175, 55), new Vector2(300, 58), () =>
        {
            server.TryUnlockUnit("Archer");
            RefreshLobbyUI();
        });

        unlockCavalryBtn = CreateButton(lobbyPanel.transform, "Cavalry Kilidini Aç (150 Altın)", new Vector2(175, 55), new Vector2(300, 58), () =>
        {
            server.TryUnlockUnit("Cavalry");
            RefreshLobbyUI();
        });

        CreateButton(lobbyPanel.transform, "MAÇ BUL (vs Yapay Zeka)", new Vector2(-160, -75), new Vector2(275, 65), () => OpenDraftPanel(true));
        CreateButton(lobbyPanel.transform, "2 OYUNCULU TEST (Aynı Ekran)", new Vector2(160, -75), new Vector2(275, 65), () => OpenDraftPanel(false));

        // 2. SIRAYLA KARAKTER SEÇİM PANELİ (DRAFT)
        draftPanel = CreatePanel(canvasObj.transform, new Color(0.06f, 0.08f, 0.12f, 0.96f));
        draftTitleText = CreateText(draftPanel.transform, "SIRAYLA KARAKTER SEÇİMİ", new Vector2(0, 255), 32, new Color(0.95f, 0.78f, 0.28f));
        draftTurnText = CreateText(draftPanel.transform, "", new Vector2(0, 195), 22, new Color(0.4f, 0.82f, 1f));

        pickInfantryBtn = CreateButton(draftPanel.transform, "Infantry Seç\n(HP:120 | Atk:35 | Hrk:2)", new Vector2(-260, 75), new Vector2(230, 95), () => PickDraftUnit("Infantry"));
        pickArcherBtn = CreateButton(draftPanel.transform, "Archer Seç\n(HP:80 | Atk:30 | Mnz:3)", new Vector2(0, 75), new Vector2(230, 95), () => PickDraftUnit("Archer"));
        pickCavalryBtn = CreateButton(draftPanel.transform, "Cavalry Seç\n(HP:100 | Atk:40 | Hrk:4)", new Vector2(260, 75), new Vector2(230, 95), () => PickDraftUnit("Cavalry"));

        draftP1ListText = CreateText(draftPanel.transform, "", new Vector2(-260, -55), 18, new Color(0.45f, 0.82f, 1f));
        draftP1ListText.GetComponent<RectTransform>().sizeDelta = new Vector2(460, 90);
        draftP2ListText = CreateText(draftPanel.transform, "", new Vector2(260, -55), 18, new Color(1f, 0.45f, 0.42f));
        draftP2ListText.GetComponent<RectTransform>().sizeDelta = new Vector2(460, 90);

        startDraftedMatchBtn = CreateButton(draftPanel.transform, "SAVAŞI BAŞLAT", new Vector2(0, -185), new Vector2(280, 62), () =>
        {
            ClearAllUnitViews();
            server.StartMatch(draftVsAI, new List<string>(p1Draft), new List<string>(p2Draft));
        });
        CreateButton(draftPanel.transform, "Seçimi Sıfırla", new Vector2(-240, -185), new Vector2(160, 50), ResetDraft);
        CreateButton(draftPanel.transform, "Lobiye Dön", new Vector2(240, -185), new Vector2(160, 50), ShowLobby);

        // 3. SAVAŞ HUD PANELİ
        battlePanel = new GameObject("BattleHUD");
        battlePanel.transform.SetParent(canvasObj.transform, false);
        RectTransform hudRt = battlePanel.AddComponent<RectTransform>();
        hudRt.anchorMin = Vector2.zero;
        hudRt.anchorMax = Vector2.one;
        hudRt.sizeDelta = Vector2.zero;

        CreateBarBackground(battlePanel.transform, new Vector2(0, 328), new Vector2(1280, 62));
        CreateBarBackground(battlePanel.transform, new Vector2(0, -322), new Vector2(1280, 72));

        turnText = CreateText(battlePanel.transform, "SIRA SENDE", new Vector2(0, 328), 23, new Color(0.4f, 0.82f, 1f));
        roundText = CreateText(battlePanel.transform, "TUR: 1 / 30", new Vector2(-490, 328), 20, Color.white);
        timerText = CreateText(battlePanel.transform, "SÜRE: 45s", new Vector2(490, 328), 21, new Color(1f, 0.82f, 0.28f));
        unitInfoText = CreateText(battlePanel.transform, "Bir birlik seçin", new Vector2(-235, -322), 18, Color.white);

        endTurnBtn = CreateButton(battlePanel.transform, "Sırayı Bitir", new Vector2(365, -322), new Vector2(195, 48), () =>
        {
            server.RequestEndTurn(server.State.currentTurnOwnerId);
        });

        surrenderBtn = CreateButton(battlePanel.transform, "Teslim Ol", new Vector2(540, -322), new Vector2(130, 48), () =>
        {
            server.RequestSurrender(server.VsAIMode ? "player_1" : server.State.currentTurnOwnerId);
        });

        // 4. MAÇ SONU PANELİ
        endPanel = CreatePanel(canvasObj.transform, new Color(0.06f, 0.08f, 0.12f, 0.94f));
        endTitleText = CreateText(endPanel.transform, "ZAFER!", new Vector2(0, 115), 42, new Color(1f, 0.85f, 0.25f));
        endTitleText.GetComponent<RectTransform>().sizeDelta = new Vector2(960, 120);
        endSummaryText = CreateText(endPanel.transform, "", new Vector2(0, 5), 22, Color.white);
        CreateButton(endPanel.transform, "Lobiye Dön", new Vector2(0, -110), new Vector2(240, 58), ShowLobby);
    }

    private void CreateBarBackground(Transform parent, Vector2 pos, Vector2 size)
    {
        GameObject bar = new GameObject("HUDBar");
        bar.transform.SetParent(parent, false);
        Image img = bar.AddComponent<Image>();
        img.color = new Color(0.05f, 0.07f, 0.11f, 0.86f);
        img.raycastTarget = false;
        RectTransform rt = bar.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private void ShowLobby()
    {
        ClearAllUnitViews();
        SetCameraForPlayer(false, true);
        lobbyPanel.SetActive(true);
        draftPanel.SetActive(false);
        battlePanel.SetActive(false);
        endPanel.SetActive(false);
        RefreshLobbyUI();
    }

    private void RefreshLobbyUI()
    {
        lobbyStatsText.text = $"Altın: {server.PlayerGold}G   |   MMR: {server.PlayerMMR}   |   Açık Birlikler: {string.Join(", ", server.UnlockedUnits)}";

        bool hasArcher = server.UnlockedUnits.Contains("Archer");
        unlockArcherBtn.interactable = !hasArcher;
        unlockArcherBtn.GetComponentInChildren<Text>().text = hasArcher ? "Archer (AÇIK)" : "Archer Kilidini Aç (100 Altın)";

        bool hasCavalry = server.UnlockedUnits.Contains("Cavalry");
        unlockCavalryBtn.interactable = !hasCavalry;
        unlockCavalryBtn.GetComponentInChildren<Text>().text = hasCavalry ? "Cavalry (AÇIK)" : "Cavalry Kilidini Aç (150 Altın)";
    }

    private GameObject CreatePanel(Transform parent, Color color)
    {
        GameObject panel = new GameObject("Panel");
        panel.transform.SetParent(parent, false);
        Image img = panel.AddComponent<Image>();
        img.color = color;
        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        return panel;
    }

    private Text CreateText(Transform parent, string content, Vector2 pos, int fontSize, Color color)
    {
        GameObject obj = new GameObject("Text");
        obj.transform.SetParent(parent, false);
        Text txt = obj.AddComponent<Text>();
        txt.font = GetDefaultFont();
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = FontStyle.Bold;
        txt.color = color;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.raycastTarget = false;
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(960, 60);
        return txt;
    }

    private Button CreateButton(Transform parent, string label, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject("Button");
        btnObj.transform.SetParent(parent, false);
        Image img = btnObj.AddComponent<Image>();
        img.color = new Color(0.18f, 0.42f, 0.72f);

        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;

        Text txt = CreateText(btnObj.transform, label, Vector2.zero, 17, Color.white);
        txt.GetComponent<RectTransform>().sizeDelta = size;
        return btn;
    }

    public static Font GetDefaultFont()
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return f != null ? f : Font.CreateDynamicFontFromOSFont("Arial", 16);
    }

    private Vector2 GetPointerPos()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    private bool IsPointerDown()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }
}