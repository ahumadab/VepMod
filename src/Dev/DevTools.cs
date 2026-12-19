#if DEBUG
using System.Linq;
using System.Text;
using UnityEngine;
using VepMod.Enemies.Whispral;
using VepMod.Photography;
using VepMod.VepFramework;

namespace VepMod.Dev;

/// <summary>
///     Dev tools: one page of keypad keys per domain, under a row of tabs. Enabled by the "Developer / Enable Dev Tools"
///     config flag; sits on the plugin's GameObject. The HUD (<see cref="OnGUI" />) is the one list of keys the tester
///     reads in game.
/// </summary>
public sealed class DevTools : MonoBehaviour
{
    private const float NearestRefreshInterval = 0.4f; // s between two cache refreshes
    private const float AimMaxDistance = 100f; // m, aim raycast range
    private const float ReferenceShortSide = 1080f; // px, the display's short side at scale 1
    private const float HudWidth = 520f; // px at scale 1
    private const float HudMargin = 10f; // px at scale 1, around the HUD and inside it
    private const int HudFontSize = 13; // at scale 1

    private static readonly VepLogger LOG = VepLogger.Create<DevTools>();
    private static readonly Color HudBackground = new(0f, 0f, 0f, 0.8f);

    private static readonly string BottomLine =
        $"\n{DevHud.KeyName("PageUp")} / {DevHud.KeyName("PageDown")} or {DevHud.KeyName("Left")} / {DevHud.KeyName("Right")} " +
        "previous / next page | " +
        $"{DevHud.KeyName("NumEnter")} hide the HUD (keypad keys need Num Lock on)";

    private readonly DevHud _hud = new();
    private DisplayInfo _display;
    private bool _hudVisible = true;
    private float _nearestRefreshTimer;
    private IDevPage[] _pages = null!;
    private float _scale;
    private float _tabHeight;
    private int _shown;
    private GUIStyle? _tabStyle;
    private GUIStyle? _textStyle;
    private string[] _titles = null!;

    /// <summary>Refreshed every few times a second, for the HUD.</summary>
    public Hallucination? NearestHallucination { get; private set; }

    /// <summary>Refreshed every few times a second, for the HUD.</summary>
    public PhotoCamera? NearestPhotoCamera { get; private set; }

    private void Awake()
    {
        _pages = new IDevPage[]
        {
            new HallucinationDevPage(this), new WhispralDevPage(this), new PlayerDevPage(), new VoiceDevPage(),
            new PhotoCameraDevPage(this)
        };
        _titles = _pages.Select(page => page.Title).ToArray();
    }

    private void Update()
    {
        if (Pressed(KeyCode.PageDown) || Pressed(KeyCode.RightArrow)) Show(_shown + 1);
        if (Pressed(KeyCode.PageUp) || Pressed(KeyCode.LeftArrow)) Show(_shown - 1);
        if (Pressed(KeyCode.KeypadEnter)) _hudVisible = !_hudVisible;
        _pages[_shown].ReadKeys();

        _nearestRefreshTimer -= Time.deltaTime;
        if (_nearestRefreshTimer <= 0f)
        {
            _nearestRefreshTimer = NearestRefreshInterval;
            RefreshNearestHallucination();
            NearestPhotoCamera = FindNearestPhotoCamera();
        }
    }

    private void Show(int page)
    {
        _shown = (page + _pages.Length) % _pages.Length;
        LOG.Debug($"DevTools: page {_pages[_shown].Title} ({_shown + 1}/{_pages.Length}).");
    }

    // The keypad keeps the dev keys clear of the F keys other debug mods (Imperium) take. Ctrl is the only modifier:
    // on Windows, Shift turns a keypad digit into a navigation key while Num Lock is on, and Alt with keypad digits
    // types a character code. The pages switch on PageUp and PageDown, which the game reads only in its debug console, and
    // on the left and right arrows, which it reads only there and in its menus: a laptop whose PageUp and PageDown sit on
    // the keypad sends them as Keypad9 and Keypad3 through Parsec.
    internal static bool Pressed(KeyCode key, bool ctrl = false)
    {
        return Input.GetKeyDown(key) &&
               (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) == ctrl;
    }

    internal static bool TryGetAimPoint(out Vector3 point)
    {
        var cam = Camera.main;
        if (cam == null)
        {
            point = Vector3.zero;
            return false;
        }

        var ray = new Ray(cam.transform.position, cam.transform.forward);
        point = Physics.Raycast(ray, out var hit, AimMaxDistance)
            ? hit.point
            : cam.transform.position + cam.transform.forward * 10f;
        return true;
    }

    /// <summary>Refreshed now, or null with a warning naming the action.</summary>
    internal Hallucination? NearestHallucinationTo(string action)
    {
        RefreshNearestHallucination();
        if (NearestHallucination == null) LOG.Warning($"DevTools: no Hallucination to {action}.");
        return NearestHallucination;
    }

    private void RefreshNearestHallucination()
    {
        var cam = Camera.main;
        var origin = cam != null ? cam.transform.position : transform.position;

        NearestHallucination = null;
        var bestSqr = float.MaxValue;
        foreach (var hallucination in FindObjectsOfType<Hallucination>())
        {
            if (hallucination == null || hallucination.ControllerTransform == null) continue;
            var sqr = (hallucination.ControllerTransform.position - origin).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                NearestHallucination = hallucination;
            }
        }
    }

    internal static PhotoCamera? FindNearestPhotoCamera()
    {
        var cam = Camera.main;
        if (cam == null) return null;

        return FindObjectsOfType<PhotoCamera>()
            .OrderBy(photoCamera => (photoCamera.transform.position - cam.transform.position).sqrMagnitude)
            .FirstOrDefault();
    }

    private void OnGUI()
    {
        if (!_hudVisible) return;

        UpdateScale();
        _hud.Clear();
        _pages[_shown].WriteHud(_hud);
        var text = new GUIContent(_hud + BottomLine);

        var margin = HudMargin * _scale;
        var width = HudWidth * _scale;
        var inner = width - 2 * margin;
        var textHeight = _textStyle!.CalcHeight(text, inner);
        var hud = new Rect(margin, margin, width, _tabHeight + textHeight + 3 * margin);

        var color = GUI.color;
        GUI.color = HudBackground;
        GUI.DrawTexture(hud, Texture2D.whiteTexture);
        GUI.color = color;
        // The cursor is locked in game: the tabs only show the page, the click they return is dropped.
        GUI.Toolbar(new Rect(hud.x + margin, hud.y + margin, inner, _tabHeight), _shown, _titles, _tabStyle);
        GUI.Label(new Rect(hud.x + margin, hud.y + 2 * margin + _tabHeight, inner, textHeight), text, _textStyle);
    }

    // From the display, not the window: the game in half a portrait screen would shrink the HUD out of reading.
    private void UpdateScale()
    {
        var display = Screen.mainWindowDisplayInfo;
        if (_textStyle != null && display.name == _display.name && display.width == _display.width &&
            display.height == _display.height)
        {
            return;
        }

        _display = display;
        _scale = Mathf.Min(display.width, display.height) / ReferenceShortSide;
        var fontSize = Mathf.RoundToInt(HudFontSize * _scale);
        _tabStyle = new GUIStyle(GUI.skin.button) { fontSize = fontSize };
        _textStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize, richText = true, wordWrap = true, normal = { textColor = Color.white }
        };
        _tabHeight = _tabStyle.CalcHeight(new GUIContent(_titles[0]), (HudWidth - 2 * HudMargin) * _scale);
        LOG.Debug($"DevTools: HUD on display {display.name}, {display.width}x{display.height}, scale {_scale:F2}.");
    }
}

/// <summary>A page of <see cref="DevTools" />: called only while it is shown.</summary>
internal interface IDevPage
{
    string Title { get; }

    void ReadKeys();

    void WriteHud(DevHud hud);
}

/// <summary>The lines a page writes to the HUD, in IMGUI rich text: its keys, then its status.</summary>
internal sealed class DevHud
{
    private readonly StringBuilder _text = new();
    private bool _statusStarted;

    internal static string KeyName(string key)
    {
        return $"<color=#FFE699>{key}</color>";
    }

    /// <summary>One line: the key, then its Ctrl variant when <paramref name="ctrlDescription" /> is given.</summary>
    public void Key(string key, string description, string? ctrlDescription = null)
    {
        _text.Append(KeyName(key)).Append(' ').Append(description);
        if (ctrlDescription != null) _text.Append(" | ").Append(KeyName("Ctrl+" + key)).Append(' ').Append(ctrlDescription);
        _text.Append('\n');
    }

    public void Status(string line)
    {
        if (!_statusStarted) _text.Append('\n');
        _statusStarted = true;
        _text.Append("<color=#BFBFBF>").Append(line).Append("</color>\n");
    }

    public void Clear()
    {
        _text.Clear();
        _statusStarted = false;
    }

    public override string ToString()
    {
        return _text.ToString();
    }
}
#endif
