using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BichonDesktopPet.Tests;

[TestClass]
public sealed class AvatarCatalogServiceTests
{
    private const string OnePixelPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+j5ZkAAAAASUVORK5CYII=";

    private string _testDirectory = null!;
    private string _assetsDirectory = null!;
    private string _userDataDirectory = null!;

    [TestInitialize]
    public void SetUp()
    {
        _testDirectory = Path.Combine(Path.GetTempPath(), "BichonDesktopPet.AvatarTests", Guid.NewGuid().ToString("N"));
        _assetsDirectory = Path.Combine(_testDirectory, "Assets");
        _userDataDirectory = Path.Combine(_testDirectory, "UserData");

        var bichonDirectory = Path.Combine(_assetsDirectory, "characters", "bichon", "base");
        Directory.CreateDirectory(bichonDirectory);
        File.WriteAllBytes(Path.Combine(bichonDirectory, "bichon-idle.png"), Convert.FromBase64String(OnePixelPngBase64));
    }

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, recursive: true);
        }
    }

    [TestMethod]
    public void Load_WhenCatalogDoesNotExist_SeedsBuiltInBichon()
    {
        var service = CreateService();

        var avatars = service.Load();

        Assert.AreEqual(1, avatars.Count);
        Assert.AreEqual(AvatarCatalogService.DefaultAvatarId, avatars[0].Id);
        Assert.AreEqual("比熊", avatars[0].Name);
        Assert.IsTrue(avatars[0].IsBuiltIn);
        Assert.IsTrue(File.Exists(service.CatalogPath));
        Assert.IsNotNull(service.ResolveImagePath(AvatarCatalogService.DefaultAvatarId));
    }

    [TestMethod]
    public void ImportImage_CopiesImageAndPersistsProfileAcrossReload()
    {
        var sourcePath = Path.Combine(_testDirectory, "border-collie.png");
        File.WriteAllBytes(sourcePath, Convert.FromBase64String(OnePixelPngBase64));

        var service = CreateService();
        service.Load();

        var imported = service.ImportImage(sourcePath, "边牧", "dog");
        var storedImagePath = service.ResolveImagePath(imported.Id);

        Assert.IsFalse(imported.IsBuiltIn);
        Assert.AreEqual("边牧", imported.Name);
        Assert.AreEqual("dog", imported.Species);
        Assert.IsNotNull(storedImagePath);
        Assert.IsTrue(File.Exists(storedImagePath));

        var reloadedService = CreateService();
        var avatars = reloadedService.Load();

        Assert.AreEqual(2, avatars.Count);
        Assert.IsNotNull(reloadedService.GetAvatar(imported.Id));
        Assert.IsNotNull(reloadedService.ResolveImagePath(imported.Id));
    }

    [TestMethod]
    public void ImportImage_RejectsFileWithMismatchedImageSignature()
    {
        var sourcePath = Path.Combine(_testDirectory, "not-an-image.png");
        File.WriteAllText(sourcePath, "this is not a PNG image");
        var service = CreateService();
        service.Load();

        Assert.ThrowsException<InvalidDataException>(
            () => service.ImportImage(sourcePath, "伪图片", "custom"));
    }

    [TestMethod]
    public void ImportImage_RejectsUnsupportedExtension()
    {
        var sourcePath = Path.Combine(_testDirectory, "image.webp");
        File.WriteAllBytes(sourcePath, Convert.FromBase64String(OnePixelPngBase64));
        var service = CreateService();
        service.Load();

        Assert.ThrowsException<InvalidDataException>(
            () => service.ImportImage(sourcePath, "图片", "custom"));
    }

    [TestMethod]
    public void ImportImage_RejectsFilesLargerThanTwentyMegabytes()
    {
        var sourcePath = Path.Combine(_testDirectory, "oversized.png");
        using (var stream = File.Create(sourcePath))
        {
            stream.SetLength(AvatarCatalogService.MaximumImageBytes + 1);
        }

        var service = CreateService();
        service.Load();

        Assert.ThrowsException<InvalidDataException>(
            () => service.ImportImage(sourcePath, "超大图片", "custom"));
    }

    [TestMethod]
    public void Delete_CannotDeleteBuiltInBichon()
    {
        var service = CreateService();
        service.Load();

        Assert.IsFalse(service.Delete(AvatarCatalogService.DefaultAvatarId));
        Assert.AreEqual(1, service.GetAvatars().Count);
    }

    [TestMethod]
    public void Delete_RemovesImportedAvatarAndKeepsBuiltInDefault()
    {
        var sourcePath = Path.Combine(_testDirectory, "cat.png");
        File.WriteAllBytes(sourcePath, Convert.FromBase64String(OnePixelPngBase64));
        var service = CreateService();
        service.Load();

        var imported = service.ImportImage(sourcePath, "猫咪", "cat");
        var storedImagePath = service.ResolveImagePath(imported.Id);

        Assert.IsTrue(service.Delete(imported.Id));
        Assert.AreEqual(1, service.GetAvatars().Count);
        Assert.AreEqual(AvatarCatalogService.DefaultAvatarId, service.GetAvatars()[0].Id);
        Assert.IsFalse(File.Exists(storedImagePath));
    }

    [TestMethod]
    public void Load_WhenCatalogIsCorrupt_RestoresDefaultAndReportsFailure()
    {
        var avatarDirectory = Path.Combine(_userDataDirectory, "avatars");
        Directory.CreateDirectory(avatarDirectory);
        File.WriteAllText(Path.Combine(avatarDirectory, "catalog.json"), "{ invalid json");

        var messages = new List<string>();
        var service = new AvatarCatalogService(_assetsDirectory, _userDataDirectory, (message, _) => messages.Add(message));

        var avatars = service.Load();

        Assert.AreEqual(1, avatars.Count);
        Assert.AreEqual(AvatarCatalogService.DefaultAvatarId, avatars[0].Id);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "avatar catalog");
    }

    [TestMethod]
    public void Load_WhenSchemaVersionOne_MigratesWithoutChangingAvatarIdsImagesOrSettings()
    {
        var avatarId = Guid.NewGuid().ToString("N");
        var avatarFolder = Path.Combine(_userDataDirectory, "avatars", avatarId);
        Directory.CreateDirectory(avatarFolder);
        var imagePath = Path.Combine(avatarFolder, "avatar.png");
        File.WriteAllBytes(imagePath, Convert.FromBase64String(OnePixelPngBase64));

        var catalogDirectory = Path.Combine(_userDataDirectory, "avatars");
        Directory.CreateDirectory(catalogDirectory);
        var catalogPath = Path.Combine(catalogDirectory, "catalog.json");
        var legacyCatalog = new
        {
            SchemaVersion = 1,
            Avatars = new[]
            {
                new
                {
                    Id = "bichon",
                    Name = "比熊",
                    Species = "dog",
                    ImagePath = "characters/bichon/base/bichon-idle.png",
                    IsBuiltIn = true,
                    CreatedAtUtc = DateTime.UnixEpoch
                },
                new
                {
                    Id = avatarId,
                    Name = "边牧",
                    Species = "dog",
                    ImagePath = avatarId + "/avatar.png",
                    IsBuiltIn = false,
                    CreatedAtUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                }
            }
        };
        File.WriteAllText(catalogPath, JsonSerializer.Serialize(legacyCatalog));

        var settingsPath = Path.Combine(_userDataDirectory, "settings.json");
        const string settingsJson = "{\"ActiveAvatarId\":\"preserve-this-selection\"}";
        Directory.CreateDirectory(_userDataDirectory);
        File.WriteAllText(settingsPath, settingsJson);

        var service = CreateService();
        var avatars = service.Load();
        var migrated = service.GetAvatar(avatarId);

        Assert.AreEqual(2, avatars.Count);
        Assert.IsNotNull(migrated);
        Assert.AreEqual("边牧", migrated.Name);
        Assert.AreEqual("dog", migrated.Species);
        Assert.AreEqual(avatarId + "/avatar.png", migrated.ImagePath);
        Assert.IsNotNull(migrated.Persona);
        Assert.AreEqual("我", migrated.Persona.SelfReference);
        Assert.IsTrue(File.Exists(imagePath));
        Assert.AreEqual(settingsJson, File.ReadAllText(settingsPath));

        using var document = JsonDocument.Parse(File.ReadAllText(catalogPath));
        Assert.AreEqual(
            AvatarCatalogService.CurrentSchemaVersion,
            document.RootElement.GetProperty("SchemaVersion").GetInt32());
    }

    [TestMethod]
    public void Load_WhenSchemaVersionTwo_MigratesToFiveWithoutLosingPersonaOrImageData()
    {
        var avatarId = Guid.NewGuid().ToString("N");
        var avatarDirectory = Path.Combine(_userDataDirectory, "avatars");
        var customAvatarDirectory = Path.Combine(avatarDirectory, avatarId);
        Directory.CreateDirectory(customAvatarDirectory);
        var imagePath = Path.Combine(customAvatarDirectory, "avatar.png");
        File.WriteAllBytes(imagePath, Convert.FromBase64String(OnePixelPngBase64));

        var catalogPath = Path.Combine(avatarDirectory, "catalog.json");
        var createdAt = new DateTime(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        var legacyCatalog = new
        {
            SchemaVersion = 2,
            Avatars = new object[]
            {
                new
                {
                    Id = AvatarCatalogService.DefaultAvatarId,
                    Name = "豆包",
                    Species = "dog",
                    Breed = "比熊",
                    Persona = new
                    {
                        Nicknames = new[] { "豆包", "小豆" },
                        SelfReference = "豆包",
                        UserAddress = "主人",
                        PersonalityTraits = new[] { "活泼", "亲人" },
                        SpeechStyle = "playful",
                        ResponseLength = "medium",
                        EmojiLevel = "high",
                        Catchphrases = new[] { "汪！豆包来啦！" }
                    },
                    ImagePath = "characters/bichon/base/bichon-idle.png",
                    IsBuiltIn = true,
                    CreatedAtUtc = createdAt
                },
                new
                {
                    Id = avatarId,
                    Name = "边牧",
                    Species = "dog",
                    Breed = "边境牧羊犬",
                    Persona = new
                    {
                        Nicknames = new[] { "小牧", "牧牧" },
                        SelfReference = "小牧",
                        UserAddress = "你",
                        PersonalityTraits = new[] { "聪明", "专注" },
                        SpeechStyle = "natural",
                        ResponseLength = "short",
                        EmojiLevel = "medium",
                        Catchphrases = new[] { "我们出发吧！" }
                    },
                    ImagePath = avatarId + "/avatar.png",
                    IsBuiltIn = false,
                    CreatedAtUtc = createdAt
                }
            }
        };
        File.WriteAllText(catalogPath, JsonSerializer.Serialize(legacyCatalog));

        var settingsPath = Path.Combine(_userDataDirectory, "settings.json");
        const string settingsJson = "{\"ActiveAvatarId\":\"preserve-v2-selection\"}";
        Directory.CreateDirectory(_userDataDirectory);
        File.WriteAllText(settingsPath, settingsJson);

        var service = CreateService();
        var avatars = service.Load();
        var migratedDefault = service.GetAvatar(AvatarCatalogService.DefaultAvatarId);
        var migratedCustom = service.GetAvatar(avatarId);

        Assert.AreEqual(2, avatars.Count);
        Assert.IsNotNull(migratedDefault);
        Assert.AreEqual("豆包", migratedDefault.Name);
        Assert.AreEqual("比熊", migratedDefault.Breed);
        CollectionAssert.AreEqual(new[] { "豆包", "小豆" }, migratedDefault.Persona.Nicknames);
        Assert.AreEqual("playful", migratedDefault.Persona.SpeechStyle);
        Assert.AreEqual(createdAt, migratedDefault.CreatedAtUtc);

        Assert.IsNotNull(migratedCustom);
        Assert.AreEqual(avatarId, migratedCustom.Id);
        Assert.AreEqual("边牧", migratedCustom.Name);
        Assert.AreEqual("dog", migratedCustom.Species);
        Assert.AreEqual("边境牧羊犬", migratedCustom.Breed);
        Assert.AreEqual(avatarId + "/avatar.png", migratedCustom.ImagePath);
        CollectionAssert.AreEqual(new[] { "小牧", "牧牧" }, migratedCustom.Persona.Nicknames);
        CollectionAssert.AreEqual(new[] { "聪明", "专注" }, migratedCustom.Persona.PersonalityTraits);
        Assert.AreEqual("小牧", migratedCustom.Persona.SelfReference);
        Assert.AreEqual("你", migratedCustom.Persona.UserAddress);
        Assert.AreEqual("natural", migratedCustom.Persona.SpeechStyle);
        Assert.AreEqual("short", migratedCustom.Persona.ResponseLength);
        Assert.AreEqual("medium", migratedCustom.Persona.EmojiLevel);
        CollectionAssert.AreEqual(new[] { "我们出发吧！" }, migratedCustom.Persona.Catchphrases);
        Assert.AreEqual(createdAt, migratedCustom.CreatedAtUtc);
        Assert.IsFalse(migratedCustom.Has3DModel);
        Assert.AreEqual(string.Empty, migratedCustom.ModelLicense);
        Assert.AreEqual(1.0, migratedCustom.ModelTransform.Scale);
        Assert.AreEqual(0.0, migratedCustom.ModelTransform.OffsetX);
        Assert.AreEqual(0.0, migratedCustom.ModelTransform.RotationYDegrees);
        Assert.IsTrue(File.Exists(imagePath));
        Assert.AreEqual(settingsJson, File.ReadAllText(settingsPath));

        using var document = JsonDocument.Parse(File.ReadAllText(catalogPath));
        Assert.AreEqual(
            AvatarCatalogService.CurrentSchemaVersion,
            document.RootElement.GetProperty("SchemaVersion").GetInt32());
        Assert.AreEqual(
            string.Empty,
            document.RootElement.GetProperty("Avatars")[1].GetProperty("ModelPath").GetString());
    }


    [TestMethod]
    public void Load_WhenSchemaVersionThree_MigratesToFiveAndPreservesGlbMetadata()
    {
        var avatarId = Guid.NewGuid().ToString("N");
        var avatarDirectory = Path.Combine(_userDataDirectory, "avatars", avatarId);
        Directory.CreateDirectory(avatarDirectory);
        var modelPath = Path.Combine(avatarDirectory, "model.glb");
        File.WriteAllText(modelPath, "test GLB placeholder");

        var catalogPath = Path.Combine(_userDataDirectory, "avatars", "catalog.json");
        var createdAt = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        var legacyCatalog = new
        {
            SchemaVersion = 3,
            Avatars = new object[]
            {
                new
                {
                    Id = AvatarCatalogService.DefaultAvatarId,
                    Name = "比熊",
                    Species = "dog",
                    Breed = "比熊",
                    ImagePath = "characters/bichon/base/bichon-idle.png",
                    IsBuiltIn = true,
                    CreatedAtUtc = DateTime.UnixEpoch
                },
                new
                {
                    Id = avatarId,
                    Name = "自定义3D",
                    Species = "custom",
                    ModelPath = avatarId + "/model.glb",
                    ModelLicense = "CC0 1.0",
                    IsBuiltIn = false,
                    CreatedAtUtc = createdAt
                }
            }
        };
        File.WriteAllText(catalogPath, JsonSerializer.Serialize(legacyCatalog));

        var settingsPath = Path.Combine(_userDataDirectory, "settings.json");
        const string settingsJson = "{\"ActiveAvatarId\":\"preserve-v3-selection\"}";
        Directory.CreateDirectory(_userDataDirectory);
        File.WriteAllText(settingsPath, settingsJson);

        var service = CreateService();
        var avatars = service.Load();
        var migrated = service.GetAvatar(avatarId);

        Assert.AreEqual(2, avatars.Count);
        Assert.IsNotNull(migrated);
        Assert.AreEqual(avatarId, migrated.Id);
        Assert.AreEqual(avatarId + "/model.glb", migrated.ModelPath);
        Assert.AreEqual("CC0 1.0", migrated.ModelLicense);
        Assert.AreEqual(createdAt, migrated.CreatedAtUtc);
        Assert.IsTrue(migrated.Has3DModel);
        Assert.AreEqual(1.0, migrated.ModelTransform.Scale);
        Assert.AreEqual(0.0, migrated.ModelTransform.OffsetX);
        Assert.AreEqual(0.0, migrated.ModelTransform.OffsetY);
        Assert.AreEqual(0.0, migrated.ModelTransform.OffsetZ);
        Assert.AreEqual(0.0, migrated.ModelTransform.RotationYDegrees);
        Assert.AreEqual(settingsJson, File.ReadAllText(settingsPath));

        using var document = JsonDocument.Parse(File.ReadAllText(catalogPath));
        Assert.AreEqual(
            AvatarCatalogService.CurrentSchemaVersion,
            document.RootElement.GetProperty("SchemaVersion").GetInt32());
        Assert.IsTrue(document.RootElement.GetProperty("Avatars")[1].TryGetProperty("ModelTransform", out _));
    }

    [TestMethod]
    public void Load_WhenSchemaVersionFour_MigratesToFiveWithEmptyRigProfile()
    {
        var avatarId = CreateModelBackedCatalog(new AvatarModelTransform { Scale = 1.5 });
        var catalogPath = Path.Combine(_userDataDirectory, "avatars", "catalog.json");
        var document = JsonNode.Parse(File.ReadAllText(catalogPath))!.AsObject();
        document["SchemaVersion"] = 4;
        foreach (var avatar in document["Avatars"]!.AsArray())
            avatar!.AsObject().Remove("RigProfile");
        File.WriteAllText(catalogPath, document.ToJsonString());

        var service = CreateService();
        service.Load();
        var migrated = service.GetAvatar(avatarId);

        Assert.IsNotNull(migrated);
        Assert.AreEqual(1.5, migrated.ModelTransform.Scale);
        Assert.AreEqual(string.Empty, migrated.RigProfile.IdleAnimationGroup);
        Assert.AreEqual(string.Empty, migrated.RigProfile.GreetingAnimationGroup);
        Assert.AreEqual(string.Empty, migrated.RigProfile.HappyAnimationGroup);
        Assert.AreEqual(string.Empty, migrated.RigProfile.ExcitedAnimationGroup);
        Assert.AreEqual(string.Empty, migrated.RigProfile.SleepyAnimationGroup);

        using var saved = JsonDocument.Parse(File.ReadAllText(catalogPath));
        Assert.AreEqual(5, saved.RootElement.GetProperty("SchemaVersion").GetInt32());
        Assert.IsTrue(saved.RootElement.GetProperty("Avatars")[1].TryGetProperty("RigProfile", out _));
    }

    [TestMethod]
    public void UpdateRigProfile_PersistsIndependentlyPerAvatarAcrossReload()
    {
        var firstAvatarId = CreateModelBackedCatalog();
        var secondAvatarId = AddSecondModelBackedAvatar();
        var service = CreateService();
        service.Load();

        service.UpdateRigProfile(firstAvatarId, new AvatarRigProfile
        {
            IdleAnimationGroup = "Bichon_Idle",
            HappyAnimationGroup = "Bichon_Happy"
        });
        service.UpdateRigProfile(secondAvatarId, new AvatarRigProfile
        {
            IdleAnimationGroup = "BorderCollie_Stand",
            SleepyAnimationGroup = "BorderCollie_Sleep"
        });

        var reloaded = CreateService();
        reloaded.Load();
        var first = reloaded.GetAvatar(firstAvatarId);
        var second = reloaded.GetAvatar(secondAvatarId);

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        Assert.AreEqual("Bichon_Idle", first.RigProfile.IdleAnimationGroup);
        Assert.AreEqual("Bichon_Happy", first.RigProfile.HappyAnimationGroup);
        Assert.AreEqual(string.Empty, first.RigProfile.SleepyAnimationGroup);
        Assert.AreEqual("BorderCollie_Stand", second.RigProfile.IdleAnimationGroup);
        Assert.AreEqual("BorderCollie_Sleep", second.RigProfile.SleepyAnimationGroup);
        Assert.AreEqual(string.Empty, second.RigProfile.HappyAnimationGroup);
    }

    [TestMethod]
    public void UpdateRigProfile_RejectsOversizedNamesAndPreservesPreviousProfile()
    {
        var avatarId = CreateModelBackedCatalog();
        var service = CreateService();
        service.Load();
        service.UpdateRigProfile(avatarId, new AvatarRigProfile { IdleAnimationGroup = "Idle" });

        Assert.ThrowsException<ArgumentException>(() => service.UpdateRigProfile(
            avatarId,
            new AvatarRigProfile { IdleAnimationGroup = new string('x', AvatarRigProfileValidator.MaximumAnimationGroupNameLength + 1) }));

        var unchanged = service.GetAvatar(avatarId);
        Assert.IsNotNull(unchanged);
        Assert.AreEqual("Idle", unchanged.RigProfile.IdleAnimationGroup);
    }


    [TestMethod]
    public void UpdateModelPresentation_PersistsTransformAndRigProfileTogetherAcrossReload()
    {
        var avatarId = CreateModelBackedCatalog(new AvatarModelTransform { Scale = 1.25 });
        var service = CreateService();
        service.Load();

        var updated = service.UpdateModelPresentation(
            avatarId,
            new AvatarModelTransform
            {
                Scale = 1.8,
                OffsetX = 0.2,
                OffsetY = -0.1,
                OffsetZ = 0.3,
                RotationYDegrees = 45
            },
            new AvatarRigProfile
            {
                IdleAnimationGroup = "Stand",
                GreetingAnimationGroup = "Wave",
                HappyAnimationGroup = "Happy"
            });

        Assert.AreEqual(1.8, updated.ModelTransform.Scale);
        Assert.AreEqual("Stand", updated.RigProfile.IdleAnimationGroup);

        var reloaded = CreateService();
        reloaded.Load();
        var restored = reloaded.GetAvatar(avatarId);

        Assert.IsNotNull(restored);
        Assert.AreEqual(1.8, restored.ModelTransform.Scale);
        Assert.AreEqual(0.2, restored.ModelTransform.OffsetX);
        Assert.AreEqual(-0.1, restored.ModelTransform.OffsetY);
        Assert.AreEqual(0.3, restored.ModelTransform.OffsetZ);
        Assert.AreEqual(45, restored.ModelTransform.RotationYDegrees);
        Assert.AreEqual("Stand", restored.RigProfile.IdleAnimationGroup);
        Assert.AreEqual("Wave", restored.RigProfile.GreetingAnimationGroup);
        Assert.AreEqual("Happy", restored.RigProfile.HappyAnimationGroup);
    }

    [TestMethod]
    public void UpdateModelPresentation_WhenCatalogIsReadOnly_RollsBackBothSettings()
    {
        var avatarId = CreateModelBackedCatalog(new AvatarModelTransform { Scale = 1.25 });
        var catalogPath = Path.Combine(_userDataDirectory, "avatars", "catalog.json");
        var document = JsonNode.Parse(File.ReadAllText(catalogPath))!.AsObject();
        document["SchemaVersion"] = AvatarCatalogService.CurrentSchemaVersion + 1;
        File.WriteAllText(catalogPath, document.ToJsonString());

        var service = CreateService();
        service.Load();

        Assert.ThrowsException<IOException>(() => service.UpdateModelPresentation(
            avatarId,
            new AvatarModelTransform { Scale = 2.5 },
            new AvatarRigProfile { IdleAnimationGroup = "Changed" }));

        var unchanged = service.GetAvatar(avatarId);
        Assert.IsNotNull(unchanged);
        Assert.AreEqual(1.25, unchanged.ModelTransform.Scale);
        Assert.AreEqual(string.Empty, unchanged.RigProfile.IdleAnimationGroup);
    }

    [TestMethod]
    public void UpdateModelPresentation_RejectsBuiltInAndImageOnlyAvatars()
    {
        var service = CreateService();
        service.Load();

        Assert.ThrowsException<InvalidOperationException>(() => service.UpdateModelPresentation(
            AvatarCatalogService.DefaultAvatarId,
            new AvatarModelTransform(),
            new AvatarRigProfile()));

        var sourcePath = Path.Combine(_testDirectory, "presentation-image-only.png");
        File.WriteAllBytes(sourcePath, Convert.FromBase64String(OnePixelPngBase64));
        var imageAvatar = service.ImportImage(sourcePath, "图片角色", "custom");

        Assert.ThrowsException<InvalidOperationException>(() => service.UpdateModelPresentation(
            imageAvatar.Id,
            new AvatarModelTransform(),
            new AvatarRigProfile()));
    }

    [TestMethod]
    public void UpdateModelPresentation_RejectsInvalidRigProfileWithoutChangingTransform()
    {
        var avatarId = CreateModelBackedCatalog(new AvatarModelTransform { Scale = 1.4 });
        var service = CreateService();
        service.Load();

        Assert.ThrowsException<ArgumentException>(() => service.UpdateModelPresentation(
            avatarId,
            new AvatarModelTransform { Scale = 2.0 },
            new AvatarRigProfile
            {
                IdleAnimationGroup = new string('x', AvatarRigProfileValidator.MaximumAnimationGroupNameLength + 1)
            }));

        var unchanged = service.GetAvatar(avatarId);
        Assert.IsNotNull(unchanged);
        Assert.AreEqual(1.4, unchanged.ModelTransform.Scale);
        Assert.AreEqual(string.Empty, unchanged.RigProfile.IdleAnimationGroup);
    }

    [TestMethod]
    public void UpdateRigProfile_RejectsBuiltInAvatar()
    {
        var service = CreateService();
        service.Load();

        Assert.ThrowsException<InvalidOperationException>(() =>
            service.UpdateRigProfile(
                AvatarCatalogService.DefaultAvatarId,
                new AvatarRigProfile { IdleAnimationGroup = "Idle" }));
    }

    [TestMethod]
    public void UpdateRigProfile_RejectsImageOnlyAvatar()
    {
        var service = CreateService();
        service.Load();
        var sourcePath = Path.Combine(_testDirectory, "image-only.png");
        File.WriteAllBytes(sourcePath, Convert.FromBase64String(OnePixelPngBase64));
        var imported = service.ImportImage(sourcePath, "图片角色", "custom");

        Assert.ThrowsException<InvalidOperationException>(() =>
            service.UpdateRigProfile(imported.Id, new AvatarRigProfile { IdleAnimationGroup = "Idle" }));
    }

    [TestMethod]
    public void Load_WhenPersistedRigProfileContainsInvalidNames_SanitizesThem()
    {
        var avatarId = CreateModelBackedCatalog();
        var catalogPath = Path.Combine(_userDataDirectory, "avatars", "catalog.json");
        var document = JsonNode.Parse(File.ReadAllText(catalogPath))!.AsObject();
        var customAvatar = document["Avatars"]!.AsArray()
            .Single(item => string.Equals(item!["Id"]!.GetValue<string>(), avatarId, StringComparison.Ordinal));
        customAvatar!["RigProfile"] = new JsonObject
        {
            ["IdleAnimationGroup"] = new string('x', AvatarRigProfileValidator.MaximumAnimationGroupNameLength + 1),
            ["GreetingAnimationGroup"] = "\u0001",
            ["HappyAnimationGroup"] = "  Happy  "
        };
        File.WriteAllText(catalogPath, document.ToJsonString());

        var service = CreateService();
        service.Load();
        var restored = service.GetAvatar(avatarId);

        Assert.IsNotNull(restored);
        Assert.AreEqual(string.Empty, restored.RigProfile.IdleAnimationGroup);
        Assert.AreEqual(string.Empty, restored.RigProfile.GreetingAnimationGroup);
        Assert.AreEqual("Happy", restored.RigProfile.HappyAnimationGroup);
    }

    [TestMethod]
    public void UpdateModelTransform_PersistsAcrossReload()
    {
        var avatarId = CreateModelBackedCatalog();
        var service = CreateService();
        service.Load();

        var updated = service.UpdateModelTransform(avatarId, new AvatarModelTransform
        {
            Scale = 1.75,
            OffsetX = 0.25,
            OffsetY = -0.5,
            OffsetZ = 0.75,
            RotationYDegrees = 90
        });

        Assert.AreEqual(1.75, updated.ModelTransform.Scale);
        Assert.AreEqual(0.25, updated.ModelTransform.OffsetX);

        var editedProfile = service.GetAvatar(avatarId);
        Assert.IsNotNull(editedProfile);
        editedProfile.Name = "更新后的测试模型";
        service.UpdateProfile(
            avatarId,
            editedProfile.Name,
            editedProfile.Species,
            editedProfile.Breed,
            editedProfile.Persona);

        var reloaded = CreateService();
        reloaded.Load();
        var restored = reloaded.GetAvatar(avatarId);

        Assert.IsNotNull(restored);
        Assert.AreEqual("更新后的测试模型", restored.Name);
        Assert.AreEqual(1.75, restored.ModelTransform.Scale);
        Assert.AreEqual(0.25, restored.ModelTransform.OffsetX);
        Assert.AreEqual(-0.5, restored.ModelTransform.OffsetY);
        Assert.AreEqual(0.75, restored.ModelTransform.OffsetZ);
        Assert.AreEqual(90.0, restored.ModelTransform.RotationYDegrees);
    }

    [TestMethod]
    public void GetAvatar_ReturnsIndependentModelTransform()
    {
        var avatarId = CreateModelBackedCatalog();
        var service = CreateService();
        service.Load();

        var first = service.GetAvatar(avatarId);
        Assert.IsNotNull(first);
        first.ModelTransform.Scale = 5.0;

        var second = service.GetAvatar(avatarId);
        Assert.IsNotNull(second);
        Assert.AreEqual(1.0, second.ModelTransform.Scale);
    }

    [TestMethod]
    public void UpdateModelTransform_IsolatedPerAvatarAcrossReload()
    {
        var firstAvatarId = CreateModelBackedCatalog();
        var secondAvatarId = AddSecondModelBackedAvatar();
        var service = CreateService();
        service.Load();

        service.UpdateModelTransform(firstAvatarId, new AvatarModelTransform
        {
            Scale = 2.0,
            OffsetX = 0.5,
            RotationYDegrees = 45
        });
        service.UpdateModelTransform(secondAvatarId, new AvatarModelTransform
        {
            Scale = 0.5,
            OffsetZ = -0.75,
            RotationYDegrees = -90
        });

        var reloaded = CreateService();
        reloaded.Load();
        var first = reloaded.GetAvatar(firstAvatarId);
        var second = reloaded.GetAvatar(secondAvatarId);

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        Assert.AreEqual(2.0, first.ModelTransform.Scale);
        Assert.AreEqual(0.5, first.ModelTransform.OffsetX);
        Assert.AreEqual(45.0, first.ModelTransform.RotationYDegrees);
        Assert.AreEqual(0.5, second.ModelTransform.Scale);
        Assert.AreEqual(-0.75, second.ModelTransform.OffsetZ);
        Assert.AreEqual(-90.0, second.ModelTransform.RotationYDegrees);
    }

    [TestMethod]
    public void UpdateModelTransform_RejectsOutOfRangeValuesAndKeepsPreviousTransform()
    {
        var avatarId = CreateModelBackedCatalog();
        var service = CreateService();
        service.Load();

        Assert.ThrowsException<ArgumentException>(() => service.UpdateModelTransform(
            avatarId,
            new AvatarModelTransform { Scale = 11.0 }));

        var unchanged = service.GetAvatar(avatarId);
        Assert.IsNotNull(unchanged);
        Assert.AreEqual(1.0, unchanged.ModelTransform.Scale);
        Assert.AreEqual(0.0, unchanged.ModelTransform.OffsetX);
    }

    [TestMethod]
    public void UpdateModelTransform_RejectsBuiltInAvatar()
    {
        var service = CreateService();
        service.Load();

        Assert.ThrowsException<InvalidOperationException>(() =>
            service.UpdateModelTransform(
                AvatarCatalogService.DefaultAvatarId,
                new AvatarModelTransform { Scale = 1.5 }));
    }

    [TestMethod]
    public void Load_WhenPersistedModelTransformIsOutOfRange_ClampsToSafeBounds()
    {
        var avatarId = CreateModelBackedCatalog(new AvatarModelTransform
        {
            Scale = 100.0,
            OffsetX = -100.0,
            OffsetY = 100.0,
            RotationYDegrees = 999.0
        });

        var service = CreateService();
        service.Load();
        var restored = service.GetAvatar(avatarId);

        Assert.IsNotNull(restored);
        Assert.AreEqual(AvatarModelTransformValidator.MaximumScale, restored.ModelTransform.Scale);
        Assert.AreEqual(AvatarModelTransformValidator.MinimumOffset, restored.ModelTransform.OffsetX);
        Assert.AreEqual(AvatarModelTransformValidator.MaximumOffset, restored.ModelTransform.OffsetY);
        Assert.AreEqual(AvatarModelTransformValidator.MaximumRotationYDegrees, restored.ModelTransform.RotationYDegrees);
    }

    [TestMethod]
    public void UpdateProfile_PersistsIdentityAndPersonaAcrossReload()
    {
        var service = CreateService();
        service.Load();

        var persona = new PersonaProfile
        {
            Nicknames = ["小豆", "豆豆"],
            SelfReference = "豆包",
            UserAddress = "主人",
            PersonalityTraits = ["活泼", "黏人", "好奇"],
            SpeechStyle = "playful",
            ResponseLength = "medium",
            EmojiLevel = "high",
            Catchphrases = ["汪！豆包来啦！"]
        };

        var updated = service.UpdateProfile(
            AvatarCatalogService.DefaultAvatarId,
            "豆包",
            "dog",
            "比熊",
            persona);

        var reloaded = CreateService();
        reloaded.Load();
        var restored = reloaded.GetAvatar(AvatarCatalogService.DefaultAvatarId);

        Assert.IsNotNull(restored);
        Assert.AreEqual("豆包", restored.Name);
        Assert.AreEqual("比熊", restored.Breed);
        Assert.AreEqual("dog", restored.Species);
        Assert.AreEqual("豆包", restored.Persona.SelfReference);
        CollectionAssert.AreEqual(new[] { "小豆", "豆豆" }, restored.Persona.Nicknames);
        CollectionAssert.AreEqual(new[] { "活泼", "黏人", "好奇" }, restored.Persona.PersonalityTraits);
        Assert.AreEqual("playful", restored.Persona.SpeechStyle);
        Assert.AreEqual("medium", restored.Persona.ResponseLength);
        Assert.AreEqual("high", restored.Persona.EmojiLevel);
        CollectionAssert.AreEqual(new[] { "汪！豆包来啦！" }, restored.Persona.Catchphrases);
        Assert.AreEqual(updated.ImagePath, restored.ImagePath);
        Assert.IsTrue(restored.IsBuiltIn);
    }

    [TestMethod]
    public void UpdateProfile_CannotChangeBuiltInBichonSpeciesOrBreed()
    {
        var service = CreateService();
        service.Load();

        var updated = service.UpdateProfile(
            AvatarCatalogService.DefaultAvatarId,
            "豆包",
            "cat",
            "布偶猫",
            new PersonaProfile());

        Assert.AreEqual("豆包", updated.Name);
        Assert.AreEqual("dog", updated.Species);
        Assert.AreEqual("比熊", updated.Breed);
        Assert.IsTrue(updated.IsBuiltIn);
    }

    [TestMethod]
    public void UpdateProfile_RejectsMoreThanThreeTraitsAndKeepsPreviousProfile()
    {
        var service = CreateService();
        service.Load();

        var invalidPersona = new PersonaProfile
        {
            PersonalityTraits = ["活泼", "黏人", "好奇", "调皮"]
        };

        Assert.ThrowsException<ArgumentException>(() => service.UpdateProfile(
            AvatarCatalogService.DefaultAvatarId,
            "不应保存",
            "dog",
            "比熊",
            invalidPersona));

        var unchanged = service.GetAvatar(AvatarCatalogService.DefaultAvatarId);
        Assert.IsNotNull(unchanged);
        Assert.AreEqual("比熊", unchanged.Name);
    }


    private string AddSecondModelBackedAvatar()
    {
        var avatarId = Guid.NewGuid().ToString("N");
        var avatarsDirectory = Path.Combine(_userDataDirectory, "avatars");
        var avatarDirectory = Path.Combine(avatarsDirectory, avatarId);
        Directory.CreateDirectory(avatarDirectory);
        File.WriteAllText(Path.Combine(avatarDirectory, "model.glb"), "test GLB placeholder");

        var catalogPath = Path.Combine(avatarsDirectory, "catalog.json");
        using var document = JsonDocument.Parse(File.ReadAllText(catalogPath));
        var profiles = new List<AvatarProfile>();
        foreach (var element in document.RootElement.GetProperty("Avatars").EnumerateArray())
        {
            var profile = JsonSerializer.Deserialize<AvatarProfile>(element.GetRawText());
            if (profile is not null) profiles.Add(profile);
        }

        profiles.Add(new AvatarProfile
        {
            Id = avatarId,
            Name = "第二个测试模型",
            Species = "custom",
            ModelPath = avatarId + "/model.glb",
            ModelLicense = "test",
            ModelTransform = new AvatarModelTransform(),
            IsBuiltIn = false,
            CreatedAtUtc = DateTime.UtcNow
        });
        File.WriteAllText(catalogPath, JsonSerializer.Serialize(new
        {
            SchemaVersion = AvatarCatalogService.CurrentSchemaVersion,
            Avatars = profiles
        }));
        return avatarId;
    }

    private string CreateModelBackedCatalog(AvatarModelTransform? transform = null)
    {
        var avatarId = Guid.NewGuid().ToString("N");
        var avatarsDirectory = Path.Combine(_userDataDirectory, "avatars");
        var avatarDirectory = Path.Combine(avatarsDirectory, avatarId);
        Directory.CreateDirectory(avatarDirectory);
        File.WriteAllText(Path.Combine(avatarDirectory, "model.glb"), "test GLB placeholder");

        var catalog = new
        {
            SchemaVersion = AvatarCatalogService.CurrentSchemaVersion,
            Avatars = new[]
            {
                new AvatarProfile
                {
                    Id = AvatarCatalogService.DefaultAvatarId,
                    Name = "比熊",
                    Species = "dog",
                    Breed = "比熊",
                    IsBuiltIn = true,
                    CreatedAtUtc = DateTime.UnixEpoch
                },
                new AvatarProfile
                {
                    Id = avatarId,
                    Name = "测试模型",
                    Species = "custom",
                    ModelPath = avatarId + "/model.glb",
                    ModelLicense = "test",
                    ModelTransform = transform ?? new AvatarModelTransform(),
                    IsBuiltIn = false,
                    CreatedAtUtc = DateTime.UtcNow
                }
            }
        };
        File.WriteAllText(
            Path.Combine(avatarsDirectory, "catalog.json"),
            JsonSerializer.Serialize(catalog));
        return avatarId;
    }

    private AvatarCatalogService CreateService() =>
        new(_assetsDirectory, _userDataDirectory);
}
