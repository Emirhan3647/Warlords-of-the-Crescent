using UnityEngine;

public enum TileVisualState
{
    Normal,
    Hover,
    MoveRange,
    AttackRange,
    Selected
}

[RequireComponent(typeof(BoxCollider))]
public class Tile : MonoBehaviour
{
    public int X { get; private set; }
    public int Y { get; private set; }
    public bool IsObstacle { get; private set; }

    private MeshRenderer baseRenderer;
    private MeshRenderer overlayRenderer;
    private GameObject overlayObj;
    private TileVisualState currentState = TileVisualState.Normal;

    public void Initialize(int x, int y, Color baseColor, bool isObstacle)
    {
        X = x;
        Y = y;
        IsObstacle = isObstacle;
        name = $"Tile_{x}_{y}";

        baseRenderer = GetComponent<MeshRenderer>();
        if (baseRenderer != null)
        {
            baseRenderer.material = CreateURPCompatibleMaterial(isObstacle ? new Color(0.25f, 0.25f, 0.28f) : baseColor);
        }

        // Vurgu katmanı (Karo üstünde ince plak)
        overlayObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        overlayObj.name = "HighlightOverlay";
        overlayObj.transform.SetParent(transform, false);
        overlayObj.transform.localPosition = new Vector3(0f, 0.52f, 0f);
        overlayObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        overlayObj.transform.localScale = new Vector3(0.92f, 0.92f, 1f);
        Destroy(overlayObj.GetComponent<Collider>());

        overlayRenderer = overlayObj.GetComponent<MeshRenderer>();
        overlayRenderer.material = CreateTransparentMaterial(Color.clear);
        overlayObj.SetActive(false);

        if (isObstacle)
        {
            GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rock.name = "ObstacleRock";
            rock.transform.SetParent(transform, false);
            rock.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            rock.transform.localScale = new Vector3(0.75f, 1.4f, 0.75f);
            Destroy(rock.GetComponent<Collider>());
            rock.GetComponent<MeshRenderer>().material = CreateURPCompatibleMaterial(new Color(0.38f, 0.36f, 0.34f));
        }
    }

    public void SetVisualState(TileVisualState state)
    {
        currentState = state;
        if (overlayObj == null || overlayRenderer == null) return;

        if (state == TileVisualState.Normal)
        {
            overlayObj.SetActive(false);
            return;
        }

        overlayObj.SetActive(true);
        Color c = state switch
        {
            TileVisualState.Hover => new Color(1f, 1f, 1f, 0.28f),
            TileVisualState.Selected => new Color(1f, 0.85f, 0.1f, 0.55f),
            TileVisualState.MoveRange => new Color(0.15f, 0.55f, 1f, 0.55f),
            TileVisualState.AttackRange => new Color(0.95f, 0.2f, 0.2f, 0.6f),
            _ => Color.clear
        };
        overlayRenderer.material.color = c;
    }

    public TileVisualState GetVisualState() => currentState;

    public static Material CreateURPCompatibleMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.color = color;
        return mat;
    }

    public static Material CreateTransparentMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        Material mat = new Material(shader);
        mat.color = color;
        // URP Transparent yüzey ayarı
        mat.SetFloat("_Surface", 1f);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.renderQueue = 3000;
        return mat;
    }
}