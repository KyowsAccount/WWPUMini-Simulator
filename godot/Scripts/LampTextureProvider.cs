using System;
using System.IO;
using Godot;

namespace Wwpu.GodotApp;

/// <summary>
/// Carrega <c>lamp_off.png</c> e <c>lamp_on.png</c> permitindo substituição direta por PNGs do usuário
/// na pasta <c>textures/</c> (ao lado do executável, em <c>res://textures/</c> ou em <c>user://textures/</c>).
/// </summary>
public static class LampTextureProvider
{
    public static (Texture2D Off, Texture2D On, string SourceDescription) LoadLampTextures()
    {
        (Texture2D? offDisk, string offSrc) = TryLoadCustom("lamp_off.png");
        (Texture2D? onDisk, string onSrc) = TryLoadCustom("lamp_on.png");

        Texture2D offTex = offDisk ?? CreateFallbackTexture(false);
        Texture2D onTex = onDisk ?? CreateFallbackTexture(true);

        string desc = offDisk is not null && onDisk is not null
            ? $"PNG ({offSrc})"
            : "Fallback procedural 16×16";
        return (offTex, onTex, desc);
    }

    private static (Texture2D? Texture, string Source) TryLoadCustom(string fileName)
    {
        string exeDir = OS.GetExecutablePath().GetBaseDir();
        string[] diskCandidates = new string[]
        {
            Path.Combine(exeDir, "textures", fileName),
            ProjectSettings.GlobalizePath($"res://textures/{fileName}"),
            ProjectSettings.GlobalizePath($"user://textures/{fileName}")
        };

        foreach (string path in diskCandidates)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                continue;
            }

            Image? image = Image.LoadFromFile(path);
            if (image is not null && !image.IsEmpty())
            {
                return (ImageTexture.CreateFromImage(image), path);
            }
        }

        string resPath = $"res://textures/{fileName}";
        if (ResourceLoader.Exists(resPath))
        {
            Texture2D? loaded = ResourceLoader.Load<Texture2D>(resPath);
            if (loaded is not null)
            {
                return (loaded, resPath);
            }
        }

        return (null, string.Empty);
    }

    private static ImageTexture CreateFallbackTexture(bool lit)
    {
        Image img = Image.CreateEmpty(16, 16, false, Image.Format.Rgba8);
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                int border = Math.Min(Math.Min(x, y), Math.Min(15 - x, 15 - y));
                double dx = (x - 7.5) / 6.0;
                double dy = (y - 7.5) / 6.0;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                Color color;
                if (!lit)
                {
                    if (border == 0)
                    {
                        color = Color.Color8(33, 25, 21);
                    }
                    else if (border == 1)
                    {
                        color = x < 14 && y < 14 ? Color.Color8(74, 57, 48) : Color.Color8(48, 37, 31);
                    }
                    else
                    {
                        float t = (float)Math.Clamp(dist * 0.9, 0.0, 1.0);
                        color = Color.Color8(87, 69, 58).Lerp(Color.Color8(58, 45, 38), t);
                    }
                }
                else
                {
                    if (border == 0)
                    {
                        color = Color.Color8(122, 66, 22);
                    }
                    else if (border == 1)
                    {
                        color = Color.Color8(232, 156, 50);
                    }
                    else if (dist < 0.4)
                    {
                        color = Color.Color8(255, 246, 200).Lerp(Color.Color8(255, 217, 102), (float)(dist / 0.4));
                    }
                    else
                    {
                        color = Color.Color8(255, 217, 102).Lerp(Color.Color8(190, 108, 28), (float)Math.Clamp((dist - 0.4) / 0.8, 0.0, 1.0));
                    }
                }

                img.SetPixel(x, y, color);
            }
        }

        return ImageTexture.CreateFromImage(img);
    }
}
