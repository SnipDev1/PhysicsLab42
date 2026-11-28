using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays compact digital readouts in the top-right corner for any instrument display
/// (IPS-1 J/J0, IPS-1 lambda, Ampermeter, Voltmeter) currently outside the camera's view.
/// </summary>
public class OffscreenInstrumentHud : MonoBehaviour
{
    private const float EnterMargin = 0.005f;
    private const float ExitMargin = 0.025f;

    private static readonly Color GreenScreenBg = new Color(0.01f, 0.04f, 0.015f, 0.98f);
    private static readonly Color GreenDigitOn = new Color(0.72f, 0.96f, 0.04f, 1f);
    private static readonly Color GreenDigitOff = new Color(0.10f, 0.16f, 0.11f, 1f);
    private static readonly Color RedScreenBg = new Color(0.05f, 0.008f, 0.008f, 0.98f);
    private static readonly Color RedDigitOn = new Color(1.00f, 0.04f, 0.04f, 1f);
    private static readonly Color RedDigitOff = new Color(0.18f, 0.06f, 0.06f, 1f);

    private sealed class DisplaySlot
    {
        public GameObject RowGo;
        public TextMeshProUGUI ValueTmp;
        public TextMeshProUGUI MetaTmp;
        public Bounds WorldBounds;
        public bool HasBounds;
        public bool IsOffscreen;
        public string LastValue;
        public string LastMeta;
        public Color LastValueColor;
    }

    private LabSetupController _lab;
    private IpsDisplayController _ips;
    private MeterDisplayController _meter;
    private Camera _cam;

    private RectTransform _rootRt;
    private RectTransform _tutorialCardRt;
    private bool _tutorialSearched;
    private float _lastTopY = float.NaN;

    private DisplaySlot _ipsJ0Slot;
    private DisplaySlot _ipsLambdaSlot;
    private DisplaySlot _ampSlot;
    private DisplaySlot _voltSlot;

    public void Initialize(LabSetupController lab, IpsDisplayController ips, MeterDisplayController meter)
    {
        _lab = lab;
        _ips = ips;
        _meter = meter;
        EnsureBuilt();
        CacheDisplayBounds();
    }

    private void Start()
    {
        if (_lab == null) _lab = LabSetupController.Instance;
        if (_ips == null) _ips = Object.FindAnyObjectByType<IpsDisplayController>();
        if (_meter == null) _meter = Object.FindAnyObjectByType<MeterDisplayController>();
        EnsureBuilt();
        CacheDisplayBounds();
    }

    private void LateUpdate()
    {
        if (_lab == null) _lab = LabSetupController.Instance;
        if (_cam == null) _cam = LabSetupController.GetMainCamera();
        if (_lab == null || _cam == null || _rootRt == null) return;

        if (!_ipsJ0Slot.HasBounds || !_ampSlot.HasBounds)
            CacheDisplayBounds();

        UpdateTopOffset();

        bool showJ0 = UpdateSlotVisibility(_ipsJ0Slot, _cam);
        bool showLambda = UpdateSlotVisibility(_ipsLambdaSlot, _cam);
        bool showAmp = UpdateSlotVisibility(_ampSlot, _cam);
        bool showVolt = UpdateSlotVisibility(_voltSlot, _cam);

        bool anyVisible = showJ0 || showLambda || showAmp || showVolt;
        if (_rootRt.gameObject.activeSelf != anyVisible)
            _rootRt.gameObject.SetActive(anyVisible);

        if (!anyVisible) return;

        if (showJ0) UpdateIpsJ0Text();
        if (showLambda) UpdateIpsLambdaText();
        if (showAmp) UpdateAmpText();
        if (showVolt) UpdateVoltText();
    }

    public static bool IsBoundsInCameraView(Camera cam, Bounds worldBounds, float viewportMargin)
    {
        if (cam == null) return true;

        Vector3 c = worldBounds.center;
        Vector3 e = worldBounds.extents;
        float minBound = viewportMargin;
        float maxBound = 1f - viewportMargin;

        for (int ix = -1; ix <= 1; ix += 2)
        {
            for (int iy = -1; iy <= 1; iy += 2)
            {
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 corner = new Vector3(c.x + e.x * ix, c.y + e.y * iy, c.z + e.z * iz);
                    Vector3 vp = cam.WorldToViewportPoint(corner);
                    if (vp.z <= 0.05f || vp.x < minBound || vp.x > maxBound || vp.y < minBound || vp.y > maxBound)
                        return false;
                }
            }
        }
        return true;
    }

    private static bool UpdateSlotVisibility(DisplaySlot slot, Camera cam)
    {
        if (!slot.HasBounds)
        {
            if (slot.RowGo.activeSelf) slot.RowGo.SetActive(false);
            slot.IsOffscreen = false;
            return false;
        }

        if (slot.IsOffscreen)
        {
            if (IsBoundsInCameraView(cam, slot.WorldBounds, ExitMargin))
                slot.IsOffscreen = false;
        }
        else
        {
            if (!IsBoundsInCameraView(cam, slot.WorldBounds, EnterMargin))
                slot.IsOffscreen = true;
        }

        if (slot.RowGo.activeSelf != slot.IsOffscreen)
            slot.RowGo.SetActive(slot.IsOffscreen);

        return slot.IsOffscreen;
    }

    private void UpdateTopOffset()
    {
        if (!_tutorialSearched && _rootRt.parent != null && _rootRt.parent.parent != null)
        {
            Transform card = _rootRt.parent.parent.Find("TutorialStepCard");
            if (card != null)
                _tutorialCardRt = card as RectTransform;
            _tutorialSearched = true;
        }

        float targetY = -16f;
        if (_tutorialCardRt != null && _tutorialCardRt.gameObject.activeInHierarchy)
        {
            float cardH = _tutorialCardRt.rect.height;
            if (cardH > 10f)
                targetY = -(16f + cardH + 10f);
        }

        if (!Mathf.Approximately(_lastTopY, targetY))
        {
            _lastTopY = targetY;
            _rootRt.anchoredPosition = new Vector2(-16f, targetY);
        }
    }

    private void UpdateIpsJ0Text()
    {
        bool on = _lab.isIpsPowered;
        string val = on ? IpsDisplayController.FormatJ0(_lab.baseCurrentIo) : "----";
        string meta = on ? "ИПС-1 · отн." : "Выкл";
        ApplySlotText(_ipsJ0Slot, val, meta, on ? GreenDigitOn : GreenDigitOff);
    }

    private void UpdateIpsLambdaText()
    {
        bool on = _lab.isIpsPowered;
        string val = on ? _lab.lambda.ToString() : "-";
        string meta = on ? $"{_lab.GetCurrentWavelengthNm()} нм" : "Выкл";
        ApplySlotText(_ipsLambdaSlot, val, meta, on ? RedDigitOn : RedDigitOff);
    }

    private void UpdateAmpText()
    {
        bool on = _lab.isMeterPowered;
        if (!on)
        {
            ApplySlotText(_ampSlot, "----", "Выкл", RedDigitOff);
            return;
        }

        string val = MeterDisplayController.FormatReading(_lab.GetMeasuredCurrent(), _lab.ampRange, out bool overload);
        string unit = _lab.isAmpMicro ? "мкА" : "мА";
        string meta = overload ? $"ПЕРЕГР. (≤{_lab.ampRange:0} {unit})" : $"{unit} (≤{_lab.ampRange:0})";
        ApplySlotText(_ampSlot, val, meta, RedDigitOn);
    }

    private void UpdateVoltText()
    {
        bool on = _lab.isMeterPowered;
        if (!on)
        {
            ApplySlotText(_voltSlot, "----", "Выкл", RedDigitOff);
            return;
        }

        string val = MeterDisplayController.FormatReading(_lab.GetMeasuredVoltage(), _lab.voltRange, out bool overload);
        string unit = _lab.isVoltMilli ? "мВ" : "В";
        string meta = overload ? $"ПЕРЕГР. (≤{_lab.voltRange:0} {unit})" : $"{unit} (≤{_lab.voltRange:0})";
        ApplySlotText(_voltSlot, val, meta, RedDigitOn);
    }

    private static void ApplySlotText(DisplaySlot slot, string val, string meta, Color valColor)
    {
        if (slot.LastValue != val)
        {
            slot.LastValue = val;
            slot.ValueTmp.text = val;
        }
        if (slot.LastMeta != meta)
        {
            slot.LastMeta = meta;
            slot.MetaTmp.text = meta;
        }
        if (slot.LastValueColor != valColor)
        {
            slot.LastValueColor = valColor;
            slot.ValueTmp.color = valColor;
            slot.ValueTmp.faceColor = (Color32)valColor;
        }
    }

    private void CacheDisplayBounds()
    {
        if (_ips != null)
        {
            _ipsJ0Slot.HasBounds = TryComputeGroupBounds(
                out _ipsJ0Slot.WorldBounds,
                _ips.digit_Io_1, _ips.digit_Io_2, _ips.digit_Io_3, _ips.digit_Io_4,
                new[] { _ips.dot_Io });
            _ipsLambdaSlot.HasBounds = TryComputeGroupBounds(out _ipsLambdaSlot.WorldBounds, _ips.digit_Lambda);
        }

        if (_meter != null)
        {
            _ampSlot.HasBounds = TryComputeGroupBounds(
                out _ampSlot.WorldBounds,
                _meter.d_A1, _meter.d_A2, _meter.d_A3, _meter.d_A4,
                new[] { _meter.dot_A1, _meter.dot_A2, _meter.dot_A3 });
            _voltSlot.HasBounds = TryComputeGroupBounds(
                out _voltSlot.WorldBounds,
                _meter.d_V1, _meter.d_V2, _meter.d_V3, _meter.d_V4,
                new[] { _meter.dot_V1, _meter.dot_V2, _meter.dot_V3 });
        }
    }

    private static bool TryComputeGroupBounds(out Bounds bounds, params GameObject[][] groups)
    {
        bounds = new Bounds();
        bool hasAny = false;

        foreach (var group in groups)
        {
            if (group == null) continue;
            foreach (var go in group)
            {
                if (go == null) continue;
                var mf = go.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds localB = mf.sharedMesh.bounds;
                    Vector3 c = localB.center;
                    Vector3 e = localB.extents;
                    for (int ix = -1; ix <= 1; ix += 2)
                    {
                        for (int iy = -1; iy <= 1; iy += 2)
                        {
                            for (int iz = -1; iz <= 1; iz += 2)
                            {
                                Vector3 wp = go.transform.TransformPoint(new Vector3(c.x + e.x * ix, c.y + e.y * iy, c.z + e.z * iz));
                                Encapsulate(ref bounds, ref hasAny, wp);
                            }
                        }
                    }
                }
                else
                {
                    Encapsulate(ref bounds, ref hasAny, go.transform.position);
                }
            }
        }

        return hasAny;
    }

    private static void Encapsulate(ref Bounds bounds, ref bool hasAny, Vector3 point)
    {
        if (!hasAny)
        {
            bounds = new Bounds(point, Vector3.zero);
            hasAny = true;
        }
        else
        {
            bounds.Encapsulate(point);
        }
    }

    private void EnsureBuilt()
    {
        if (_rootRt != null) return;

        RectTransform panel = MainMenuUiFactory.CreatePanel(
            transform, "OffscreenInstrumentsPanel", MainMenuUiFactory.ModalCardColor, true, false);
        panel.anchorMin = new Vector2(1f, 1f);
        panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 1f);
        panel.anchoredPosition = new Vector2(-16f, -16f);
        panel.sizeDelta = new Vector2(310f, 100f);

        var vl = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(14, 14, 10, 12);
        vl.spacing = 6f;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        var csf = panel.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var header = MainMenuUiFactory.CreateText(
            panel, "Header", "ПОКАЗАНИЯ ПРИБОРОВ",
            13f, FontStyles.Bold, MainMenuUiFactory.TextSecondary, TextAlignmentOptions.Left, false);
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;

        MainMenuUiFactory.CreateDivider(panel, 1f);

        _ipsJ0Slot = CreateSlot(panel, "Row_IpsJ0", "ИПС-1  J/J0", GreenScreenBg, GreenDigitOff);
        _ipsLambdaSlot = CreateSlot(panel, "Row_IpsLambda", "ИПС-1  λ", RedScreenBg, RedDigitOff);
        _ampSlot = CreateSlot(panel, "Row_Ampermeter", "Амперметр", RedScreenBg, RedDigitOff);
        _voltSlot = CreateSlot(panel, "Row_Voltmeter", "Вольтметр", RedScreenBg, RedDigitOff);

        _rootRt = panel;
        _rootRt.gameObject.SetActive(false);
    }

    private static DisplaySlot CreateSlot(RectTransform parent, string name, string title, Color screenBg, Color initialDigitColor)
    {
        var rowGo = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        var rowRt = rowGo.GetComponent<RectTransform>();
        rowRt.SetParent(parent, false);

        var hl = rowGo.GetComponent<HorizontalLayoutGroup>();
        hl.spacing = 10f;
        hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childControlWidth = true;
        hl.childControlHeight = true;
        hl.childForceExpandWidth = false;
        hl.childForceExpandHeight = false;

        rowGo.GetComponent<LayoutElement>().preferredHeight = 40f;

        // Left: label + unit/range meta
        var leftGo = new GameObject("Info", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        var leftRt = leftGo.GetComponent<RectTransform>();
        leftRt.SetParent(rowRt, false);
        var leftVl = leftGo.GetComponent<VerticalLayoutGroup>();
        leftVl.spacing = 1f;
        leftVl.childControlWidth = true;
        leftVl.childControlHeight = true;
        leftVl.childForceExpandWidth = true;
        leftVl.childForceExpandHeight = false;
        leftGo.GetComponent<LayoutElement>().flexibleWidth = 1f;

        MainMenuUiFactory.CreateText(
            leftRt, "Title", title,
            15f, FontStyles.Bold, MainMenuUiFactory.TextPrimary, TextAlignmentOptions.MidlineLeft, false);

        var metaTmp = MainMenuUiFactory.CreateText(
            leftRt, "Meta", "Выкл",
            12f, FontStyles.Normal, MainMenuUiFactory.TextSecondary, TextAlignmentOptions.MidlineLeft, false);

        // Right: instrument-style digital readout box
        RectTransform boxRt = MainMenuUiFactory.CreatePanel(rowRt, "Screen", screenBg, false, false);
        var boxLe = boxRt.gameObject.AddComponent<LayoutElement>();
        boxLe.preferredWidth = 112f;
        boxLe.preferredHeight = 36f;

        var valTmp = MainMenuUiFactory.CreateText(
            boxRt, "Digits", "----",
            22f, FontStyles.Bold, initialDigitColor, TextAlignmentOptions.MidlineRight, false);
        valTmp.faceColor = (Color32)initialDigitColor;
        var valRt = valTmp.rectTransform;
        valRt.anchorMin = Vector2.zero;
        valRt.anchorMax = Vector2.one;
        valRt.offsetMin = new Vector2(8f, 2f);
        valRt.offsetMax = new Vector2(-8f, -2f);

        rowGo.SetActive(false);

        return new DisplaySlot
        {
            RowGo = rowGo,
            ValueTmp = valTmp,
            MetaTmp = metaTmp,
            LastValueColor = initialDigitColor
        };
    }
}
