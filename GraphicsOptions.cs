using ImGuiNET;
using RecompOne.Runtime;
using RecompOne.Runtime.Config;
using RecompOne.Runtime.Events;
using RecompOne.Runtime.Host;
using RecompOne.Runtime.Host.Window;

namespace Deception;

/// <summary>
/// Colour precision, texture/movie filtering and optional side art for a 16:9 frame.
/// The game picture stays 4:3. A 16:9 frame leaves the spare columns for the
/// images in border/, or black when the borders are hidden.
/// </summary>
public static class GraphicsOptions
{
    public const string AnisoKey = "Anisotropy";
    public const string MipKey = "Mipmaps";
    public const string FrameKey = "Frame";
    public const string HideBordersKey = "HideBorders";
    public const string ScaleKey = "WindowScale";
    public const string TrueColorKey = "TrueColor";
    public const string SmoothTexturesKey = "SmoothTextures";
    public const string SmoothMoviesKey = "SmoothMovies";

    const float SixteenNine = 16f / 9f;
    const int PictureW = 320;
    const int PictureH = 240;

    static readonly int[] Levels = [1, 2, 4, 8, 16];
    static readonly string[] AnisoLabels = ["", "2", "4", "8", "16"];
    static readonly string[] FrameLabels = ["4:3", "16:9"];
    static readonly string[] ScaleLabels = new string[8];

    static bool _wide;
    static bool _hide;
    static int _scale = 4;
    static bool _tried;
    static uint _left, _right;

    public static void Install()
    {
        Localization.Merge(Strings);
        SettingsRegistry.Extend("display.render_scale", Draw);
        OutputView.Prepare = EnsureArt;
        Event.AddListener<RuntimeReadyEvent>(_ => Apply());
    }

    public static void Apply()
    {
        ApplyImageQuality();
        int stored = ConfigManager.View.GetInt(AnisoKey, 16);
        GteDepth.Anisotropy = Snap(stored);
        GteDepth.Mipmaps = ConfigManager.View.GetBool(MipKey, true);
        _wide = ConfigManager.View.GetString(FrameKey, "4:3") == "16:9";
        _hide = ConfigManager.View.GetBool(HideBordersKey, false);
        _scale = Math.Clamp(ConfigManager.View.GetInt(ScaleKey, 4), 1, 8);
        Push();
        FitWindow();
        var (w, h) = ContentSize();
        Console.WriteLine($"[deception] aniso {GteDepth.Anisotropy}, mipmaps {(GteDepth.Mipmaps ? "on" : "off")}, " +
                          $"frame {(_wide ? "16:9" : "4:3")}, borders {(_wide && !_hide ? "on" : "off")}, " +
                          $"window {_scale}x ({w}x{h}), sharp walls {(ConfigManager.Game.HighDetailWalls ? "on" : "off")}; " +
                          $"true color {GteDepth.TrueColor}, texture smoothing {GteDepth.BilinearTextures} " +
                          $"(supported {GteDepth.BilinearTexturesSupported}), movie smoothing {GteDepth.SmoothMovies}");
    }

    internal static void ApplyImageQuality()
    {
        GteDepth.TrueColor = ConfigManager.View.GetBool(TrueColorKey, true);
        GteDepth.BilinearTextures = ConfigManager.View.GetBool(SmoothTexturesKey, true);
        GteDepth.SmoothMovies = ConfigManager.View.GetBool(SmoothMoviesKey, true);
    }

    static void Draw()
    {
        bool trueColor = GteDepth.TrueColor;
        if (ImGui.Checkbox(Localization.T("kagero.graphics.true_color"), ref trueColor))
        {
            ConfigManager.View.SetBool(TrueColorKey, trueColor);
            ApplyImageQuality();
            ConfigManager.SaveView(PanelManager.Panels);
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(Localization.T("kagero.graphics.true_color.hint"));

        bool smoothTextures = GteDepth.BilinearTextures;
        if (!GteDepth.BilinearTexturesSupported) ImGui.BeginDisabled();
        if (ImGui.Checkbox(Localization.T("kagero.graphics.smooth_textures"), ref smoothTextures))
        {
            ConfigManager.View.SetBool(SmoothTexturesKey, smoothTextures);
            ApplyImageQuality();
            ConfigManager.SaveView(PanelManager.Panels);
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(Localization.T("kagero.graphics.smooth_textures.hint"));
        if (!GteDepth.BilinearTexturesSupported) ImGui.EndDisabled();

        bool smoothMovies = GteDepth.SmoothMovies;
        if (ImGui.Checkbox(Localization.T("kagero.graphics.smooth_movies"), ref smoothMovies))
        {
            ConfigManager.View.SetBool(SmoothMoviesKey, smoothMovies);
            ApplyImageQuality();
            ConfigManager.SaveView(PanelManager.Panels);
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(Localization.T("kagero.graphics.smooth_movies.hint"));

        AnisoLabels[0] = Localization.T("kagero.graphics.anisotropy.off");
        int aniso = IndexOf(GteDepth.Anisotropy);
        if (ImGui.Combo(Localization.T("kagero.graphics.anisotropy"), ref aniso, AnisoLabels, AnisoLabels.Length))
        {
            GteDepth.Anisotropy = Levels[aniso];
            ConfigManager.View.SetInt(AnisoKey, Levels[aniso]);
            ConfigManager.SaveView(PanelManager.Panels);
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Localization.T("kagero.graphics.anisotropy.hint"));

        bool mips = GteDepth.Mipmaps;
        if (ImGui.Checkbox(Localization.T("kagero.graphics.mipmaps"), ref mips))
        {
            GteDepth.Mipmaps = mips;
            ConfigManager.View.SetBool(MipKey, mips);
            ConfigManager.SaveView(PanelManager.Panels);
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Localization.T("kagero.graphics.mipmaps.hint"));

        bool sharp = ConfigManager.Game.HighDetailWalls;
        if (ImGui.Checkbox(Localization.T("kagero.graphics.sharp"), ref sharp))
        {
            ConfigManager.Game.HighDetailWalls = sharp;
            ConfigManager.SaveGame();
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Localization.T("kagero.graphics.sharp.hint"));

        FillScaleLabels();
        int scale = _scale - 1;
        if (ImGui.Combo(Localization.T("kagero.graphics.window_size"), ref scale, ScaleLabels, ScaleLabels.Length))
        {
            _scale = scale + 1;
            ConfigManager.View.SetInt(ScaleKey, _scale);
            ConfigManager.SaveView(PanelManager.Panels);
            FitWindow();
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Localization.T("kagero.graphics.window_size.hint"));

        int frame = _wide ? 1 : 0;
        if (ImGui.Combo(Localization.T("kagero.graphics.frame"), ref frame, FrameLabels, FrameLabels.Length))
        {
            _wide = frame == 1;
            ConfigManager.View.SetString(FrameKey, _wide ? "16:9" : "4:3");
            ConfigManager.SaveView(PanelManager.Panels);
            Push();
            FitWindow();
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Localization.T("kagero.graphics.frame.hint"));

        if (!_wide) ImGui.BeginDisabled();
        if (ImGui.Checkbox(Localization.T("kagero.graphics.hide_borders"), ref _hide))
        {
            ConfigManager.View.SetBool(HideBordersKey, _hide);
            ConfigManager.SaveView(PanelManager.Panels);
            Push();
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(Localization.T("kagero.graphics.hide_borders.hint"));
        if (!_wide) ImGui.EndDisabled();
    }

    // Game-specific settings travel with the source payload. The runtime owns
    // the common settings; merging here also handles a live language change.
    const string Strings = """
    {"strings": {
      "kagero.graphics.true_color": {
        "en": "24-bit colour (less dithering)", "pt-BR": "Cor em 24 bits (menos quadriculado)", "es-419": "Color de 24 bits (menos tramado)"
      },
      "kagero.graphics.true_color.hint": {
        "en": "Keeps smooth shaded colours without adding the PS1 dither pattern. Dithering already in the original artwork remains.",
        "pt-BR": "Preserva as cores dos sombreamentos sem adicionar o quadriculado do PS1. O padrão já gravado na arte original permanece.",
        "es-419": "Conserva los colores del sombreado sin añadir el tramado de PS1. El patrón incluido en el arte original permanece."
      },
      "kagero.graphics.smooth_textures": {
        "en": "Smooth enlarged textures", "pt-BR": "Suavizar texturas ampliadas", "es-419": "Suavizar texturas ampliadas"
      },
      "kagero.graphics.smooth_textures.hint": {
        "en": "Blends neighbouring texture colours in OpenGL 3.3/4.5. Reduces block edges; may soften text. Does not create HD detail. Turn off for the original pixel grid.",
        "pt-BR": "Mistura cores vizinhas das texturas no OpenGL 3.3/4.5. Reduz as bordas dos pixels e pode suavizar letras. Não cria detalhes HD. Desative para manter os pixels originais.",
        "es-419": "Mezcla colores vecinos de las texturas en OpenGL 3.3/4.5. Reduce los bordes de píxel y puede suavizar letras. No crea detalles HD. Desactívalo para conservar los píxeles originales."
      },
      "kagero.graphics.smooth_movies": {
        "en": "Smooth videos", "pt-BR": "Suavizar vídeos", "es-419": "Suavizar videos"
      },
      "kagero.graphics.smooth_movies.hint": {
        "en": "Interpolates decoded video pixels when enlarged. The original video resolution and compression remain unchanged.",
        "pt-BR": "Interpola os pixels dos vídeos ao ampliar. A resolução e a compressão do vídeo original continuam limitando o detalhe.",
        "es-419": "Interpola los píxeles de video al ampliarlos. La resolución y la compresión originales siguen limitando el detalle."
      },
      "kagero.graphics.anisotropy": {
        "en": "Anisotropic filtering", "pt-BR": "Filtragem anisotrópica", "es-419": "Filtrado anisotrópico"
      },
      "kagero.graphics.anisotropy.off": {
        "en": "1 (off)", "pt-BR": "1 (desativada)", "es-419": "1 (desactivado)"
      },
      "kagero.graphics.anisotropy.hint": {
        "en": "Improves texture clarity at oblique angles. 1 disables the filter.",
        "pt-BR": "Melhora a nitidez das texturas vistas de lado. O valor 1 desativa o filtro.",
        "es-419": "Mejora la nitidez de las texturas vistas de lado. El valor 1 desactiva el filtro."
      },
      "kagero.graphics.mipmaps": {
        "en": "Mipmaps", "pt-BR": "Suavizar texturas distantes", "es-419": "Suavizar texturas lejanas"
      },
      "kagero.graphics.mipmaps.hint": {
        "en": "Uses smaller texture versions to reduce shimmering in the distance.",
        "pt-BR": "Usa versões menores das texturas para reduzir a cintilação à distância.",
        "es-419": "Usa versiones más pequeñas de las texturas para reducir el parpadeo a distancia."
      },
      "kagero.graphics.sharp": {
        "en": "Sharp walls and doors", "pt-BR": "Paredes e portas mais nítidas", "es-419": "Paredes y puertas más nítidas"
      },
      "kagero.graphics.sharp.hint": {
        "en": "Keeps the more detailed wall and door textures visible at greater distances.",
        "pt-BR": "Mantém as texturas mais detalhadas de paredes e portas visíveis a distâncias maiores.",
        "es-419": "Mantiene visibles las texturas más detalladas de paredes y puertas a mayor distancia."
      },
      "kagero.graphics.window_size": {
        "en": "Window size", "pt-BR": "Tamanho da janela", "es-419": "Tamaño de la ventana"
      },
      "kagero.graphics.window_size.hint": {
        "en": "Multiplies the 320×240 picture size. Render scale controls detail inside it. The menu bar is outside this size.",
        "pt-BR": "Multiplica a imagem de 320×240. A escala de renderização controla o detalhamento interno. A barra de menu fica fora desse tamanho.",
        "es-419": "Multiplica la imagen de 320×240. La escala de renderizado controla el detalle interno. La barra de menú queda fuera de este tamaño."
      },
      "kagero.graphics.frame": {
        "en": "Frame", "pt-BR": "Formato da janela", "es-419": "Formato de la ventana"
      },
      "kagero.graphics.frame.hint": {
        "en": "16:9 adds side art around the 4:3 game picture. 4:3 fits the window to the picture.",
        "pt-BR": "16:9 adiciona ilustrações laterais à imagem 4:3 do jogo. 4:3 ajusta a janela à imagem.",
        "es-419": "16:9 añade ilustraciones laterales a la imagen 4:3 del juego. 4:3 ajusta la ventana a la imagen."
      },
      "kagero.graphics.hide_borders": {
        "en": "Hide borders", "pt-BR": "Ocultar ilustrações laterais", "es-419": "Ocultar ilustraciones laterales"
      },
      "kagero.graphics.hide_borders.hint": {
        "en": "Leaves the side bars black.", "pt-BR": "Deixa as faixas laterais pretas.", "es-419": "Deja las franjas laterales negras."
      }
    }}
    """;

    static void EnsureArt()
    {
        if (_tried) return;
        _tried = true;
        _left = Load("left-border.jpg");
        _right = Load("right-border.jpg");
        if (_left == 0 || _right == 0)
            Console.WriteLine("[deception] border images were not found");
        Push();
    }

    static uint Load(string name)
    {
        string? path = Find(name);
        if (path == null) return 0;
        try { return HostWindow.UploadImage(File.ReadAllBytes(path), smooth: true); }
        catch (Exception e)
        {
            Console.WriteLine($"[deception] border {name}: {e.Message}");
            return 0;
        }
    }

    static string? Find(string name)
    {
        foreach (var root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var direct = Path.Combine(root, "border", name);
            if (File.Exists(direct)) return direct;
            var packed = Path.Combine(root, "content", "border", name);
            if (File.Exists(packed)) return packed;
        }
        return null;
    }

    static void Push() =>
        OutputView.SetSideBorders(_wide ? SixteenNine : 0f, _wide && !_hide, _left, _right);

    static void FitWindow()
    {
        var (w, h) = ContentSize();
        HostWindow.SetContentSize(w, h);
    }

    static (int W, int H) ContentSize()
    {
        int height = PictureH * _scale;
        int width = _wide ? (int)MathF.Round(height * SixteenNine) : PictureW * _scale;
        return (width, height);
    }

    static void FillScaleLabels()
    {
        for (int i = 1; i <= ScaleLabels.Length; i++)
        {
            int height = PictureH * i;
            int width = _wide ? (int)MathF.Round(height * SixteenNine) : PictureW * i;
            ScaleLabels[i - 1] = $"{i}x  {width}x{height}";
        }
    }

    static int Snap(int n)
    {
        int best = 1;
        foreach (int level in Levels)
            if (n >= level) best = level;
        return best;
    }

    static int IndexOf(int n)
    {
        for (int i = 0; i < Levels.Length; i++)
            if (Levels[i] == n) return i;
        return Levels.Length - 1;
    }
}
