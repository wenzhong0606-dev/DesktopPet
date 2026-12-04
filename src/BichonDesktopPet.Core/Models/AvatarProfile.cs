using System;
using System.Text.Json.Serialization;

namespace BichonDesktopPet.Core.Models;

/// <summary>
/// Metadata for one locally available desktop companion.
/// ImagePath and ModelPath are optional relative paths to packaged or imported assets.
/// </summary>
public sealed class AvatarProfile
{
    public string Id { get; set; } = string.Empty;

    /// <summary>Management label used to distinguish avatars in the role list; never the pet's conversational name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Simple species/type metadata, such as dog, cat, or custom.</summary>
    public string Species { get; set; } = "custom";

    /// <summary>Optional breed or character subtype, e.g. Bichon Frise or Border Collie.</summary>
    public string Breed { get; set; } = string.Empty;

    /// <summary>Per-avatar identity and communication preferences.</summary>
    public PersonaProfile Persona { get; set; } = new();

    [JsonIgnore]
    public string PrimaryNicknameDisplay
    {
        get
        {
            var nickname = Persona?.Nicknames is { Count: > 0 } ? Persona.Nicknames[0] : string.Empty;
            return string.IsNullOrWhiteSpace(nickname) ? "尚未设置宠物昵称" : $"宠物昵称：{nickname}";
        }
    }

    [JsonIgnore]
    public string SpeciesDisplayName => Species switch
    {
        "dog" => "狗狗",
        "cat" => "猫咪",
        "rabbit" => "兔子",
        "reptile" => "爬行动物",
        "humanoid" => "人形角色",
        _ => "自定义"
    };

    public string ImagePath { get; set; } = string.Empty;

    /// <summary>Optional self-contained GLB 2.0 model path relative to the avatar storage root.</summary>
    public string ModelPath { get; set; } = string.Empty;

    /// <summary>Optional user-provided source or license note for the imported model.</summary>
    public string ModelLicense { get; set; } = string.Empty;

    /// <summary>Per-avatar display transform; does not modify the source GLB file.</summary>
    public AvatarModelTransform ModelTransform { get; set; } = new();

    /// <summary>Per-avatar mapping from behavior states to existing GLB animation groups.</summary>
    public AvatarRigProfile RigProfile { get; set; } = new();

    [JsonIgnore]
    public bool Has3DModel => !string.IsNullOrWhiteSpace(ModelPath);

    [JsonIgnore]
    public string AssetTypeDisplay => Has3DModel ? "含 3D 模型" : "图片角色";

    public bool IsBuiltIn { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
