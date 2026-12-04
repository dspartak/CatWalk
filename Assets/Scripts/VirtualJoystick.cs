using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Элементы джойстика")]
    public RectTransform handle;
    public float maxRadius = 80f;

    [Header("Цель управления")]
    public CatDirectControl cat;

    [Header("Авто-спрайты (если не заданы в Inspector)")]
    public bool autoGenerateCircleSprites = true;

    public static bool IsDragging { get; private set; }
    public Vector2 InputVector { get; private set; }

    public static void ClearDragState() => IsDragging = false;

    private RectTransform bg;
    private static Sprite cachedBgSprite;
    private static Sprite cachedHandleSprite;

    void Awake()
    {
        bg = GetComponent<RectTransform>();

        if (autoGenerateCircleSprites)
        {
            ApplyDefaultSprites();
        }
    }

    void Start()
    {
        EnsureCatReference();
    }

    void OnDisable()
    {
        ResetJoystick();
    }

    public void OnPointerDown(PointerEventData e)
    {
        IsDragging = true;
        OnDrag(e);
    }

    public void OnDrag(PointerEventData e)
    {
        if (bg == null) bg = GetComponent<RectTransform>();
        if (bg == null) return;

        EnsureCatReference();

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            bg, e.position, e.pressEventCamera, out Vector2 pos))
        {
            return;
        }

        float radius = Mathf.Max(1f, maxRadius);
        InputVector = Vector2.ClampMagnitude(pos / radius, 1f);

        if (handle != null)
            handle.anchoredPosition = InputVector * radius;

        if (cat != null)
            cat.SetInput(InputVector);
    }

    public void OnPointerUp(PointerEventData e)
    {
        ResetJoystick();
    }

    public void ResetJoystick()
    {
        IsDragging = false;
        InputVector = Vector2.zero;

        if (handle != null)
            handle.anchoredPosition = Vector2.zero;

        if (cat != null)
            cat.SetInput(Vector2.zero);
    }

    private void EnsureCatReference()
    {
        if (cat != null) return;

        cat = Object.FindAnyObjectByType<CatDirectControl>();
        if (cat != null) return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) player = GameObject.Find("Cat");
        if (player != null)
        {
            cat = player.GetComponent<CatDirectControl>();
            if (cat == null) cat = player.AddComponent<CatDirectControl>();
        }
    }

    private void ApplyDefaultSprites()
    {
        Image bgImg = GetComponent<Image>();
        if (bgImg != null && bgImg.sprite == null)
        {
            if (cachedBgSprite == null)
            {
                cachedBgSprite = CreateCircleSprite(
                    128,
                    new Color(0.16f, 0.12f, 0.08f, 0.55f),
                    new Color(0.95f, 0.78f, 0.42f, 0.85f),
                    0.07f
                );
            }
            bgImg.sprite = cachedBgSprite;
            bgImg.color = Color.white;
        }

        if (handle != null)
        {
            Image handleImg = handle.GetComponent<Image>();
            if (handleImg != null && handleImg.sprite == null)
            {
                if (cachedHandleSprite == null)
                {
                    cachedHandleSprite = CreateCircleSprite(
                        96,
                        new Color(1f, 0.86f, 0.45f, 0.92f),
                        new Color(1f, 0.96f, 0.82f, 1f),
                        0.1f
                    );
                }
                handleImg.sprite = cachedHandleSprite;
                handleImg.color = Color.white;
            }
        }
    }

    private static Sprite CreateCircleSprite(int size, Color fill, Color border, float borderThickness)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float half = (size - 1) * 0.5f;
        float invRadius = 1f / half;
        float aa = 2f * invRadius;
        float innerEdge = 1f - borderThickness;

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float dy = (y - half) * invRadius;
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) * invRadius;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                if (dist > 1f)
                {
                    pixels[y * size + x] = Color.clear;
                }
                else
                {
                    float outerAlpha = Mathf.Clamp01((1f - dist) / aa);
                    float borderBlend = Mathf.Clamp01((dist - innerEdge) / Mathf.Max(0.001f, aa));
                    Color c = Color.Lerp(fill, border, borderBlend);
                    c.a *= outerAlpha;
                    pixels[y * size + x] = c;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
