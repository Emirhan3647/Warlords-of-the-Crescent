using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class UnitView : MonoBehaviour
{
    public string UnitId { get; private set; }
    public string OwnerId { get; private set; }
    public string UnitType { get; private set; }

    private Transform modelRoot;
    private Transform weaponPivot;
    private Transform healthCanvasTransform;
    private Slider hpSlider;
    private Text hpText;
    private Camera mainCam;

    private Vector3 targetWorldPos;
    private bool isMoving;
    private bool isDead;
    private float idlePhase;
    private readonly System.Collections.Generic.List<Renderer> bodyRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Color> originalColors = new System.Collections.Generic.List<Color>();

    public void Initialize(BattleUnitData data, Vector3 worldPos, bool isPlayerOne, GameObject customPrefab = null)
    {
        UnitId = data.unitId;
        OwnerId = data.ownerId;
        UnitType = data.unitType;
        targetWorldPos = worldPos;
        transform.position = worldPos;
        transform.rotation = Quaternion.Euler(0f, isPlayerOne ? 0f : 180f, 0f);
        mainCam = Camera.main;
        idlePhase = Random.Range(0f, Mathf.PI * 2f);

        Color teamColor = isPlayerOne ? new Color(0.18f, 0.58f, 1f) : new Color(0.92f, 0.24f, 0.22f);
        Color accentColor = isPlayerOne ? new Color(0.88f, 0.72f, 0.26f) : new Color(0.26f, 0.22f, 0.25f);

        // 1. Parlayan Takım Halkası + İç Altın Hale
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "TeamRing";
        ring.transform.SetParent(transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        ring.transform.localScale = new Vector3(0.94f, 0.02f, 0.94f);
        Destroy(ring.GetComponent<Collider>());
        ring.GetComponent<MeshRenderer>().material = Tile.CreateURPCompatibleMaterial(teamColor);

        GameObject innerRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        innerRing.name = "TeamRingInner";
        innerRing.transform.SetParent(transform, false);
        innerRing.transform.localPosition = new Vector3(0f, 0.026f, 0f);
        innerRing.transform.localScale = new Vector3(0.76f, 0.018f, 0.76f);
        Destroy(innerRing.GetComponent<Collider>());
        innerRing.GetComponent<MeshRenderer>().material = Tile.CreateURPCompatibleMaterial(accentColor);

        modelRoot = new GameObject("ModelRoot").transform;
        modelRoot.SetParent(transform, false);

        if (customPrefab != null)
        {
            GameObject model = Instantiate(customPrefab, modelRoot);
            model.transform.localPosition = Vector3.zero;
        }
        else
        {
            BuildDetailedLowPolyUnit(data.unitType, teamColor, accentColor);
        }

        // Tüm renderer renklerini hasar parlaması için kaydet
        foreach (var r in modelRoot.GetComponentsInChildren<MeshRenderer>())
        {
            bodyRenderers.Add(r);
            originalColors.Add(r.material.color);
        }

        BuildWorldHealthBar(data.currentHp, data.maxHp, teamColor);
    }

    private void BuildDetailedLowPolyUnit(string type, Color teamColor, Color accentColor)
    {
        Material teamMat = Tile.CreateURPCompatibleMaterial(teamColor);
        Material trimMat = Tile.CreateURPCompatibleMaterial(accentColor);
        Material steelMat = Tile.CreateURPCompatibleMaterial(new Color(0.82f, 0.85f, 0.90f));
        Material darkSteelMat = Tile.CreateURPCompatibleMaterial(new Color(0.32f, 0.35f, 0.40f));
        Material skinMat = Tile.CreateURPCompatibleMaterial(new Color(0.92f, 0.76f, 0.62f));
        Material woodMat = Tile.CreateURPCompatibleMaterial(new Color(0.46f, 0.27f, 0.13f));
        Material leatherMat = Tile.CreateURPCompatibleMaterial(new Color(0.28f, 0.17f, 0.10f));
        Material horseMat = Tile.CreateURPCompatibleMaterial(new Color(0.40f, 0.24f, 0.14f));
        Material maneMat = Tile.CreateURPCompatibleMaterial(new Color(0.14f, 0.10f, 0.08f));
        Material featherMat = Tile.CreateURPCompatibleMaterial(new Color(0.95f, 0.92f, 0.82f));

        weaponPivot = new GameObject("WeaponPivot").transform;
        weaponPivot.SetParent(modelRoot, false);

        if (type == "Infantry")
        {
            // Çizmeler ve Dizlikli Bacaklar
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.12f, 0.08f, 0.03f), new Vector3(0.14f, 0.14f, 0.22f), leatherMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0.12f, 0.08f, 0.03f), new Vector3(0.14f, 0.14f, 0.22f), leatherMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.12f, 0.29f, 0f), new Vector3(0.14f, 0.34f, 0.16f), darkSteelMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0.12f, 0.29f, 0f), new Vector3(0.14f, 0.34f, 0.16f), darkSteelMat);
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(-0.12f, 0.34f, 0.08f), new Vector3(0.11f, 0.11f, 0.09f), steelMat);
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(0.12f, 0.34f, 0.08f), new Vector3(0.11f, 0.11f, 0.09f), steelMat);

            // Etek / Pelerin & Kemer
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.50f, 0f), new Vector3(0.46f, 0.08f, 0.30f), leatherMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.50f, 0.15f), new Vector3(0.12f, 0.09f, 0.04f), trimMat); // Kemer tokası
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.64f, -0.18f), new Vector3(0.44f, 0.72f, 0.05f), teamMat, Quaternion.Euler(8f, 0f, 0f)); // Pelerin

            // Zırhlı Gövde & Omuzluklar
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.76f, 0f), new Vector3(0.46f, 0.48f, 0.28f), steelMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.76f, 0.02f), new Vector3(0.30f, 0.46f, 0.29f), teamMat); // Takım cübbesi şeridi
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.80f, 0.16f), new Vector3(0.18f, 0.18f, 0.03f), trimMat); // Göğüs arması
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(-0.30f, 0.94f, 0f), new Vector3(0.24f, 0.22f, 0.26f), steelMat);
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(0.30f, 0.94f, 0f), new Vector3(0.24f, 0.22f, 0.26f), steelMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.30f, 0.95f, 0f), new Vector3(0.25f, 0.05f, 0.27f), trimMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0.30f, 0.95f, 0f), new Vector3(0.25f, 0.05f, 0.27f), trimMat);

            // Kafa, Vizörlü Miğfer & Sorguç
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(0f, 1.17f, 0f), new Vector3(0.30f, 0.32f, 0.30f), skinMat);
            CreatePart(modelRoot, PrimitiveType.Cylinder, new Vector3(0f, 1.24f, 0f), new Vector3(0.34f, 0.16f, 0.34f), steelMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.18f, 0.16f), new Vector3(0.26f, 0.06f, 0.04f), darkSteelMat); // Vizör yarığı
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.40f, -0.02f), new Vector3(0.08f, 0.18f, 0.34f), teamMat); // Sorguç
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.35f, -0.20f), new Vector3(0.07f, 0.22f, 0.12f), trimMat, Quaternion.Euler(22f, 0f, 0f));

            // Sol Kol & Büyük Altın Çerçeveli Kule Kalkan
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.32f, 0.72f, 0.08f), new Vector3(0.12f, 0.36f, 0.12f), darkSteelMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.36f, 0.72f, 0.24f), new Vector3(0.08f, 0.74f, 0.50f), trimMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.39f, 0.72f, 0.24f), new Vector3(0.04f, 0.60f, 0.36f), teamMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.42f, 0.72f, 0.24f), new Vector3(0.03f, 0.38f, 0.08f), trimMat); // Kalkan haçı dikey
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.42f, 0.72f, 0.24f), new Vector3(0.03f, 0.08f, 0.26f), trimMat); // Kalkan haçı yatay
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(-0.43f, 0.72f, 0.24f), new Vector3(0.06f, 0.12f, 0.12f), steelMat); // Göbek

            // Sağ Kol & Kılıç (WeaponPivot içinde sallanacak)
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0.32f, 0.72f, 0.06f), new Vector3(0.12f, 0.32f, 0.12f), darkSteelMat);
            weaponPivot.localPosition = new Vector3(0.34f, 0.76f, 0.14f);
            CreatePart(weaponPivot, PrimitiveType.Sphere, new Vector3(0f, 0.02f, -0.02f), new Vector3(0.09f, 0.09f, 0.09f), trimMat); // Topuz
            CreatePart(weaponPivot, PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0.10f), new Vector3(0.055f, 0.12f, 0.055f), leatherMat, Quaternion.Euler(90f, 0f, 0f)); // Kabza
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(0f, 0.05f, 0.22f), new Vector3(0.28f, 0.065f, 0.08f), trimMat); // Balçak
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(0f, 0.28f, 0.36f), new Vector3(0.065f, 0.68f, 0.12f), steelMat); // Namlu
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(0f, 0.62f, 0.40f), new Vector3(0.055f, 0.14f, 0.08f), steelMat); // Kılıç ucu
        }
        else if (type == "Archer")
        {
            // Deri Çizmeler & Bacaklar
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.10f, 0.08f, 0.03f), new Vector3(0.12f, 0.14f, 0.20f), leatherMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0.10f, 0.08f, 0.03f), new Vector3(0.12f, 0.14f, 0.20f), leatherMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.10f, 0.29f, 0f), new Vector3(0.12f, 0.34f, 0.14f), woodMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0.10f, 0.29f, 0f), new Vector3(0.12f, 0.34f, 0.14f), woodMat);

            // Pelerin, Kemer & Yan Çanta
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.68f, -0.17f), new Vector3(0.42f, 0.72f, 0.05f), trimMat, Quaternion.Euler(10f, 0f, 0f));
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.50f, 0f), new Vector3(0.39f, 0.07f, 0.28f), leatherMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.22f, 0.46f, 0.02f), new Vector3(0.10f, 0.14f, 0.14f), woodMat); // Kemer çantası

            // Tunik Gövde & Omuz Atkısı
            CreatePart(modelRoot, PrimitiveType.Cylinder, new Vector3(0f, 0.74f, 0f), new Vector3(0.36f, 0.30f, 0.26f), teamMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.94f, 0f), new Vector3(0.42f, 0.10f, 0.30f), leatherMat);

            // Kafa & Kapüşon
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(0f, 1.15f, 0f), new Vector3(0.28f, 0.30f, 0.28f), skinMat);
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(0f, 1.21f, -0.04f), new Vector3(0.35f, 0.34f, 0.35f), teamMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.28f, -0.20f), new Vector3(0.18f, 0.16f, 0.16f), teamMat, Quaternion.Euler(-24f, 0f, 0f)); // Kapüşon ucu

            // Sırt Sadağı + Tüylü Oklar
            CreatePart(modelRoot, PrimitiveType.Cylinder, new Vector3(-0.14f, 0.85f, -0.22f), new Vector3(0.13f, 0.28f, 0.13f), leatherMat, Quaternion.Euler(14f, 0f, -20f));
            CreatePart(modelRoot, PrimitiveType.Cylinder, new Vector3(-0.19f, 1.09f, -0.28f), new Vector3(0.025f, 0.12f, 0.025f), woodMat, Quaternion.Euler(14f, 0f, -20f));
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.21f, 1.18f, -0.30f), new Vector3(0.06f, 0.08f, 0.02f), featherMat, Quaternion.Euler(14f, 0f, -20f));
            CreatePart(modelRoot, PrimitiveType.Cylinder, new Vector3(-0.14f, 1.10f, -0.26f), new Vector3(0.025f, 0.12f, 0.025f), woodMat, Quaternion.Euler(12f, 0f, -12f));
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.15f, 1.19f, -0.28f), new Vector3(0.06f, 0.08f, 0.02f), teamMat, Quaternion.Euler(12f, 0f, -12f));

            // Kollar
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.23f, 0.78f, 0.12f), new Vector3(0.10f, 0.10f, 0.28f), teamMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0.22f, 0.80f, 0.14f), new Vector3(0.10f, 0.10f, 0.30f), teamMat);

            // Kavisli Yay + Kiriş + Hazır Ok (WeaponPivot)
            weaponPivot.localPosition = new Vector3(0.22f, 0.82f, 0.24f);
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(0f, 0f, 0.12f), new Vector3(0.05f, 0.62f, 0.07f), woodMat);
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(0f, 0f, 0.13f), new Vector3(0.065f, 0.16f, 0.08f), leatherMat); // Tutamak
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(0f, 0.38f, 0.02f), new Vector3(0.045f, 0.26f, 0.06f), trimMat, Quaternion.Euler(-35f, 0f, 0f));
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(0f, -0.38f, 0.02f), new Vector3(0.045f, 0.26f, 0.06f), trimMat, Quaternion.Euler(35f, 0f, 0f));
            CreatePart(weaponPivot, PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.08f), new Vector3(0.015f, 0.44f, 0.015f), steelMat); // Yay kirişi
            CreatePart(weaponPivot, PrimitiveType.Cylinder, new Vector3(-0.04f, 0f, 0.14f), new Vector3(0.022f, 0.28f, 0.022f), woodMat, Quaternion.Euler(90f, 0f, 0f)); // Hazır ok
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(-0.04f, 0f, 0.42f), new Vector3(0.05f, 0.05f, 0.08f), steelMat); // Ok temreni
        }
        else if (type == "Cavalry")
        {
            // Savaş Atı (Gövde, Boyun, Baş, Alın Zırhı, Yele, Kuyruk)
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.56f, 0f), new Vector3(0.42f, 0.38f, 0.90f), horseMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.84f, 0.40f), new Vector3(0.24f, 0.46f, 0.26f), horseMat, Quaternion.Euler(26f, 0f, 0f));
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.92f, 0.26f), new Vector3(0.09f, 0.42f, 0.10f), maneMat, Quaternion.Euler(26f, 0f, 0f)); // Yele
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.00f, 0.56f), new Vector3(0.21f, 0.21f, 0.38f), horseMat, Quaternion.Euler(14f, 0f, 0f));
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.06f, 0.62f), new Vector3(0.16f, 0.14f, 0.24f), steelMat, Quaternion.Euler(14f, 0f, 0f)); // Alın zırhı (Chamfron)
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.07f, 1.15f, 0.46f), new Vector3(0.05f, 0.12f, 0.06f), horseMat); // Kulak
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0.07f, 1.15f, 0.46f), new Vector3(0.05f, 0.12f, 0.06f), horseMat); // Kulak
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.44f, -0.50f), new Vector3(0.11f, 0.44f, 0.11f), maneMat, Quaternion.Euler(22f, 0f, 0f)); // Kuyruk

            // Eyer ve Takım Örtüsü
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.64f, -0.02f), new Vector3(0.48f, 0.30f, 0.54f), teamMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.50f, -0.02f), new Vector3(0.50f, 0.05f, 0.56f), trimMat); // Altın kenarlık

            // 4 At Bacağı + Toynaklar
            Vector3[] legPositions =
            {
                new Vector3(-0.15f, 0.23f, 0.32f),
                new Vector3(0.15f, 0.23f, 0.32f),
                new Vector3(-0.15f, 0.23f, -0.32f),
                new Vector3(0.15f, 0.23f, -0.32f)
            };
            foreach (var lp in legPositions)
            {
                CreatePart(modelRoot, PrimitiveType.Cube, lp, new Vector3(0.10f, 0.40f, 0.10f), horseMat);
                CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(lp.x, 0.05f, lp.z), new Vector3(0.11f, 0.08f, 0.12f), maneMat); // Toynak
            }

            // Süvari Binici + Pelerin + Omuzluklar
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.00f, -0.05f), new Vector3(0.38f, 0.44f, 0.26f), steelMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.00f, -0.04f), new Vector3(0.24f, 0.42f, 0.28f), teamMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 0.90f, -0.24f), new Vector3(0.36f, 0.56f, 0.05f), teamMat, Quaternion.Euler(22f, 0f, 0f)); // Pelerin
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(-0.24f, 1.14f, -0.05f), new Vector3(0.18f, 0.17f, 0.18f), steelMat);
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(0.24f, 1.14f, -0.05f), new Vector3(0.18f, 0.17f, 0.18f), steelMat);

            // Baş, Miğfer & Sorguç
            CreatePart(modelRoot, PrimitiveType.Sphere, new Vector3(0f, 1.38f, -0.05f), new Vector3(0.28f, 0.30f, 0.28f), steelMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.37f, 0.09f), new Vector3(0.20f, 0.05f, 0.04f), darkSteelMat); // Vizör
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(0f, 1.54f, -0.06f), new Vector3(0.07f, 0.16f, 0.30f), trimMat); // Sorguç

            // Sol Kolda Süvari Kalkanı
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.28f, 1.00f, 0.06f), new Vector3(0.07f, 0.46f, 0.34f), trimMat);
            CreatePart(modelRoot, PrimitiveType.Cube, new Vector3(-0.31f, 1.00f, 0.06f), new Vector3(0.04f, 0.36f, 0.24f), teamMat);

            // Uzun Süvari Mızrağı + Takım Flaması (WeaponPivot)
            weaponPivot.localPosition = new Vector3(0.30f, 1.02f, 0.12f);
            CreatePart(weaponPivot, PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0.40f), new Vector3(0.055f, 0.72f, 0.055f), woodMat, Quaternion.Euler(82f, 0f, 0f));
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(0f, 0.18f, 1.06f), new Vector3(0.08f, 0.08f, 0.26f), steelMat, Quaternion.Euler(-8f, 0f, 0f));
            CreatePart(weaponPivot, PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.80f), new Vector3(0.03f, 0.22f, 0.30f), teamMat, Quaternion.Euler(-8f, 0f, 0f)); // Flama
        }
    }

    private void CreatePart(Transform parent, PrimitiveType primitive, Vector3 localPos, Vector3 localScale, Material mat, Quaternion? rot = null)
    {
        GameObject part = GameObject.CreatePrimitive(primitive);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = localScale;
        if (rot.HasValue) part.transform.localRotation = rot.Value;
        Destroy(part.GetComponent<Collider>());
        part.GetComponent<MeshRenderer>().material = mat;
    }

    private void BuildWorldHealthBar(int currentHp, int maxHp, Color teamColor)
    {
        GameObject canvasObj = new GameObject("HealthCanvas");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = new Vector3(0f, 1.98f, 0f);
        canvasObj.transform.localScale = Vector3.one * 0.011f;

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        healthCanvasTransform = canvasObj.transform;
        canvasObj.GetComponent<RectTransform>().sizeDelta = new Vector2(120f, 34f);

        GameObject bgObj = new GameObject("BG");
        bgObj.transform.SetParent(canvasObj.transform, false);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.05f, 0.06f, 0.09f, 0.92f);
        bgObj.GetComponent<RectTransform>().sizeDelta = new Vector2(112f, 16f);

        GameObject sliderObj = new GameObject("HPSlider");
        sliderObj.transform.SetParent(canvasObj.transform, false);
        hpSlider = sliderObj.AddComponent<Slider>();
        hpSlider.interactable = false;
        hpSlider.transition = Selectable.Transition.None;
        sliderObj.GetComponent<RectTransform>().sizeDelta = new Vector2(106f, 11f);

        GameObject fillArea = new GameObject("FillArea");
        fillArea.transform.SetParent(sliderObj.transform, false);
        RectTransform fillAreaRt = fillArea.AddComponent<RectTransform>();
        fillAreaRt.anchorMin = Vector2.zero;
        fillAreaRt.anchorMax = Vector2.one;
        fillAreaRt.sizeDelta = Vector2.zero;

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(fillArea.transform, false);
        Image fillImg = fill.AddComponent<Image>();
        fillImg.color = teamColor;
        RectTransform fillRt = fill.GetComponent<RectTransform>();
        fillRt.sizeDelta = Vector2.zero;
        hpSlider.fillRect = fillRt;

        GameObject textObj = new GameObject("HPText");
        textObj.transform.SetParent(canvasObj.transform, false);
        hpText = textObj.AddComponent<Text>();
        hpText.font = WarlordsDemoManager.GetDefaultFont();
        hpText.fontSize = 15;
        hpText.fontStyle = FontStyle.Bold;
        hpText.alignment = TextAnchor.MiddleCenter;
        hpText.color = Color.white;
        RectTransform textRt = textObj.GetComponent<RectTransform>();
        textRt.anchoredPosition = new Vector2(0f, 16f);
        textRt.sizeDelta = new Vector2(130f, 24f);

        UpdateHealth(currentHp, maxHp);
    }

    public void MoveTo(Vector3 newWorldPos)
    {
        if (Vector3.Distance(targetWorldPos, newWorldPos) > 0.05f)
        {
            Vector3 dir = (newWorldPos - transform.position);
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(dir);
            isMoving = true;
        }
        targetWorldPos = newWorldPos;
    }

    public void PlayAttackAnimation(Vector3 targetPos, UnitView targetView = null, int damageDealt = 0)
    {
        Vector3 dir = targetPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(dir);

        if (UnitType == "Archer")
            StartCoroutine(RangedAttackRoutine(targetPos, targetView, damageDealt));
        else
            StartCoroutine(MeleeAttackRoutine(targetPos, targetView, damageDealt));
    }

    private IEnumerator MeleeAttackRoutine(Vector3 targetPos, UnitView targetView, int damageDealt)
    {
        Vector3 start = transform.position;
        Vector3 lungeTarget = start + (targetPos - start).normalized * 0.48f;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime * 7f;
            float curve = Mathf.Sin(t * Mathf.PI);
            transform.position = Vector3.Lerp(start, lungeTarget, curve);
            if (weaponPivot != null)
                weaponPivot.localRotation = Quaternion.Euler(curve * 65f, 0f, 0f);
            yield return null;
        }

        if (weaponPivot != null) weaponPivot.localRotation = Quaternion.identity;
        transform.position = targetWorldPos;

        if (targetView != null)
            targetView.PlayHitReaction(damageDealt);
    }

    private IEnumerator RangedAttackRoutine(Vector3 targetPos, UnitView targetView, int damageDealt)
    {
        // Yay germe hareketi
        if (modelRoot != null) modelRoot.localRotation = Quaternion.Euler(-12f, 0f, 0f);

        // 3D Uçan Ok oluştur
        GameObject arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(arrow.GetComponent<Collider>());
        arrow.transform.localScale = new Vector3(0.05f, 0.05f, 0.55f);
        arrow.GetComponent<MeshRenderer>().material = Tile.CreateURPCompatibleMaterial(new Color(1f, 0.85f, 0.25f));

        Vector3 startPos = transform.position + Vector3.up * 1.1f;
        Vector3 endPos = targetPos + Vector3.up * 0.9f;
        float flightTime = 0.28f;
        float elapsed = 0f;

        while (elapsed < flightTime)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / flightTime);
            Vector3 pos = Vector3.Lerp(startPos, endPos, p);
            pos.y += Mathf.Sin(p * Mathf.PI) * 1.1f; // Parabolik ok yayı
            arrow.transform.position = pos;
            arrow.transform.LookAt(endPos);
            yield return null;
        }

        Destroy(arrow);
        if (modelRoot != null) modelRoot.localRotation = Quaternion.identity;

        if (targetView != null)
            targetView.PlayHitReaction(damageDealt);
    }

    public void PlayHitReaction(int damage)
    {
        StartCoroutine(HitFlashRoutine());
        if (damage > 0)
            SpawnFloatingDamageText(damage);
    }

    private IEnumerator HitFlashRoutine()
    {
        for (int i = 0; i < bodyRenderers.Count; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].material.color = Color.white;

        Vector3 baseLocal = Vector3.zero;
        for (int s = 0; s < 4; s++)
        {
            if (modelRoot != null)
                modelRoot.localPosition = new Vector3(Random.Range(-0.08f, 0.08f), 0f, Random.Range(-0.08f, 0.08f));
            yield return new WaitForSeconds(0.04f);
        }

        if (modelRoot != null) modelRoot.localPosition = baseLocal;
        for (int i = 0; i < bodyRenderers.Count; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].material.color = originalColors[i];
    }

    private void SpawnFloatingDamageText(int damage)
    {
        GameObject dmgObj = new GameObject("FloatingDamage");
        dmgObj.transform.position = transform.position + Vector3.up * 2.2f;
        dmgObj.transform.localScale = Vector3.one * 0.016f;

        Canvas c = dmgObj.AddComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        Text t = dmgObj.AddComponent<Text>();
        t.font = WarlordsDemoManager.GetDefaultFont();
        t.text = $"-{damage}";
        t.fontSize = 26;
        t.fontStyle = FontStyle.Bold;
        t.color = new Color(1f, 0.3f, 0.2f);
        t.alignment = TextAnchor.MiddleCenter;
        dmgObj.GetComponent<RectTransform>().sizeDelta = new Vector2(140f, 50f);

        StartCoroutine(FloatAndFadeRoutine(dmgObj));
    }

    private IEnumerator FloatAndFadeRoutine(GameObject obj)
    {
        float t = 0f;
        while (t < 0.9f && obj != null)
        {
            t += Time.deltaTime;
            obj.transform.position += Vector3.up * (Time.deltaTime * 1.3f);
            if (mainCam != null) obj.transform.rotation = mainCam.transform.rotation;
            yield return null;
        }
        if (obj != null) Destroy(obj);
    }

    public void PlayDeathAndDestroy()
    {
        if (isDead) return;
        isDead = true;
        StartCoroutine(DeathRoutine());
    }

    private IEnumerator DeathRoutine()
    {
        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.deltaTime;
            float p = t / 0.45f;
            if (modelRoot != null)
            {
                modelRoot.localRotation = Quaternion.Euler(p * 85f, 0f, 0f);
                modelRoot.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.2f, p);
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    public void UpdateHealth(int currentHp, int maxHp)
    {
        if (hpSlider != null)
        {
            hpSlider.maxValue = maxHp;
            hpSlider.value = Mathf.Max(0, currentHp);
        }
        if (hpText != null)
        {
            hpText.text = $"{UnitType} {Mathf.Max(0, currentHp)}";
        }
    }

    private void Update()
    {
        if (isDead) return;

        float dist = Vector3.Distance(transform.position, targetWorldPos);
        if (dist > 0.01f)
        {
            transform.position = Vector3.Lerp(transform.position, targetWorldPos, Time.deltaTime * 8.5f);
            // Yürüme zıplaması (Hop)
            if (modelRoot != null)
            {
                float hop = Mathf.Abs(Mathf.Sin(Time.time * 16f)) * 0.16f;
                modelRoot.localPosition = new Vector3(0f, hop, 0f);
            }
        }
        else
        {
            if (isMoving)
            {
                isMoving = false;
                if (modelRoot != null) modelRoot.localPosition = Vector3.zero;
            }

            // Bekleme (Idle) nefes alma animasyonu
            if (modelRoot != null)
            {
                float breathe = Mathf.Sin(Time.time * 3.2f + idlePhase) * 0.03f;
                modelRoot.localScale = new Vector3(1f - breathe * 0.4f, 1f + breathe, 1f - breathe * 0.4f);
            }
        }

        if (healthCanvasTransform != null && mainCam != null)
        {
            healthCanvasTransform.rotation = mainCam.transform.rotation;
        }
    }
}