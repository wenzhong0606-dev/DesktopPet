using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using BichonDesktopPet.App.Services;
using BichonDesktopPet.Core.Models;
using BichonDesktopPet.Core.Services;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;
using WpfMessageBox = System.Windows.MessageBox;
using WpfMessageBoxButton = System.Windows.MessageBoxButton;
using WpfMessageBoxImage = System.Windows.MessageBoxImage;
using WpfMessageBoxResult = System.Windows.MessageBoxResult;

namespace BichonDesktopPet.App.Views;

public partial class AvatarManagerWindow : Window
{
    private readonly AvatarCatalogService _catalog;
    private readonly Func<string, (bool Success, bool Saved)> _setActiveAvatar;
    private readonly Func<string, (bool Success, bool Saved)> _deleteAvatar;
    private readonly Func<string> _getActiveAvatarId;
    private readonly Func<string, AvatarModelTransform, AvatarRigProfile?, Task> _applyAvatarModelTransform;
    private readonly Func<string, Task> _refreshActiveAvatarModel;

    public AvatarManagerWindow(
        AvatarCatalogService catalog,
        Func<string, (bool Success, bool Saved)> setActiveAvatar,
        Func<string, (bool Success, bool Saved)> deleteAvatar,
        Func<string> getActiveAvatarId,
        Func<string, AvatarModelTransform, AvatarRigProfile?, Task> applyAvatarModelTransform,
        Func<string, Task> refreshActiveAvatarModel)
    {
        InitializeComponent();

        _catalog = catalog;
        _setActiveAvatar = setActiveAvatar;
        _deleteAvatar = deleteAvatar;
        _getActiveAvatarId = getActiveAvatarId;
        _applyAvatarModelTransform = applyAvatarModelTransform;
        _refreshActiveAvatarModel = refreshActiveAvatarModel;

        RefreshAvatars();
    }

    private void RefreshAvatars(string? preferredId = null)
    {
        var avatars = _catalog.GetAvatars();
        AvatarListBox.ItemsSource = avatars;

        var activeId = _getActiveAvatarId();
        AvatarListBox.SelectedItem =
            avatars.FirstOrDefault(avatar => avatar.Id == preferredId) ??
            avatars.FirstOrDefault(avatar => avatar.Id == activeId) ??
            avatars.FirstOrDefault();

        var activeAvatar = avatars.FirstOrDefault(avatar => avatar.Id == activeId);
        var activeNickname = activeAvatar is null
            ? null
            : PersonaProfileValidator.NormalizeOrDefault(activeAvatar.Persona).Nicknames.FirstOrDefault();
        CurrentAvatarText.Text = activeAvatar is null
            ? "当前角色：未选择"
            : string.IsNullOrWhiteSpace(activeNickname)
                ? $"当前角色：{activeAvatar.Name}（尚未设置宠物昵称）"
                : $"当前宠物：{activeNickname} · 管理标签：{activeAvatar.Name}";

        UpdateButtons();
    }

    private void AvatarListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateButtons();
        ModelLicenseTextBox.Text = (AvatarListBox.SelectedItem as AvatarProfile)?.ModelLicense ?? string.Empty;
    }

    private void UpdateButtons()
    {
        var selected = AvatarListBox.SelectedItem as AvatarProfile;
        SetActiveButton.IsEnabled = selected is not null &&
            (selected.IsBuiltIn || _catalog.ResolveImagePath(selected.Id) is not null ||
             _catalog.ResolveModelPath(selected.Id) is not null);
        EditPersonaButton.IsEnabled = selected is not null;
        DeleteButton.IsEnabled = selected is { IsBuiltIn: false };
        Preview3DButton.IsEnabled = selected is { Has3DModel: true } &&
            _catalog.ResolveModelPath(selected.Id) is not null;
        ReplaceModelButton.IsEnabled = selected is { IsBuiltIn: false };
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new WpfOpenFileDialog
        {
            Title = "选择要导入的角色图片",
            Filter = "支持的图片 (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var name = AvatarNameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);
        }

        var species = (SpeciesComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "custom";

        try
        {
            var fileSize = new FileInfo(dialog.FileName).Length;
            if (fileSize <= 0 || fileSize > AvatarCatalogService.MaximumImageBytes)
            {
                throw new InvalidDataException("图片文件必须大于 0 字节且不能超过 20 MB。");
            }

            ValidateImageCanBeDecoded(dialog.FileName);
            var imported = _catalog.ImportImage(dialog.FileName, name, species);
            AvatarNameTextBox.Text = imported.Name;
            RefreshAvatars(imported.Id);
            StatusText.Text = "图片已复制到本地角色库。选择「设为当前角色」即可切换。";
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to import a local avatar image.", exception);
            StatusText.Text = exception.Message;
        }
    }

    private async void ImportModel_Click(object sender, RoutedEventArgs e) =>
        await ImportModelAsync(replaceSelected: true);

    private async void ImportModelAsNew_Click(object sender, RoutedEventArgs e) =>
        await ImportModelAsync(replaceSelected: false);

    private async Task ImportModelAsync(bool replaceSelected)
    {
        const string rightsMessage = "导入前请确认你拥有该模型的使用权，或已获得作者授权。勾选确认后才能继续。";
        if (ModelRightsConfirmedCheckBox.IsChecked != true)
        {
            StatusText.Text = rightsMessage;
            WpfMessageBox.Show(this, rightsMessage, "需要确认模型使用权",
                WpfMessageBoxButton.OK, WpfMessageBoxImage.Warning);
            return;
        }

        var selected = AvatarListBox.SelectedItem as AvatarProfile;
        if (replaceSelected && (selected is null || selected.IsBuiltIn))
        {
            const string selectionMessage = "请先选择一个本地角色。内置比熊受保护，不能替换其模型。";
            StatusText.Text = selectionMessage;
            WpfMessageBox.Show(this, selectionMessage, "无法替换角色模型",
                WpfMessageBoxButton.OK, WpfMessageBoxImage.Information);
            return;
        }

        var dialog = new WpfOpenFileDialog
        {
            Title = replaceSelected ? "选择要替换到所选角色的 GLB 模型" : "选择要导入的新角色 GLB 模型",
            Filter = "GLB 2.0 模型 (*.glb)|*.glb",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;

        if (replaceSelected)
        {
            var replacePrompt =
                $"即将替换本地角色「{selected!.Name}」的 GLB 模型。\n\n" +
                "角色 ID、名称、类型、图片、昵称、人设、Transform 和动作映射都会保留；" +
                "只替换模型文件。填写新的授权说明时才会更新原授权说明。\n\n是否继续？";
            if (WpfMessageBox.Show(this, replacePrompt, "替换现有角色模型",
                WpfMessageBoxButton.YesNo, WpfMessageBoxImage.Warning) != WpfMessageBoxResult.Yes)
            {
                StatusText.Text = "已取消替换；原角色和模型均未更改。";
                ModelRightsConfirmedCheckBox.IsChecked = false;
                return;
            }
        }

        var name = AvatarNameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
            name = Path.GetFileNameWithoutExtension(dialog.FileName);
        var species = (SpeciesComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "custom";

        try
        {
            var importer = new GlbAvatarImportService(_catalog, AppLogger.Log);
            AvatarProfile CommitImport(bool allowResourceWarnings) =>
                replaceSelected
                    ? importer.Replace(dialog.FileName, selected!.Id, ModelLicenseTextBox.Text,
                        allowResourceWarnings: allowResourceWarnings, modelRightsConfirmed: true)
                    : importer.Import(dialog.FileName, name, species, ModelLicenseTextBox.Text,
                        allowResourceWarnings: allowResourceWarnings, modelRightsConfirmed: true);

            AvatarProfile imported;
            try
            {
                imported = CommitImport(allowResourceWarnings: false);
            }
            catch (GlbResourceWarningException warning)
            {
                var action = replaceSelected ? "替换所选角色的模型" : "创建新角色";
                var prompt = warning.Inspection.WarningMessage + "\n\n" +
                    warning.Inspection.MetricsSummary +
                    $"\n\n模型已通过安全检查，但可能增加桌宠的内存和显卡负担。仍要继续{action}吗？";
                if (WpfMessageBox.Show(this, prompt, "模型资源较大",
                    WpfMessageBoxButton.YesNo, WpfMessageBoxImage.Warning) != WpfMessageBoxResult.Yes)
                {
                    StatusText.Text = replaceSelected
                        ? "已取消替换；原模型和角色资料未更改。"
                        : "已取消导入；未创建角色记录。";
                    ModelRightsConfirmedCheckBox.IsChecked = false;
                    return;
                }
                imported = CommitImport(allowResourceWarnings: true);
            }

            AvatarNameTextBox.Text = imported.Name;
            ModelLicenseTextBox.Text = imported.ModelLicense;
            RefreshAvatars(imported.Id);
            StatusText.Text = replaceSelected
                ? $"已更新「{imported.Name}」的 GLB 模型；原角色资料和配置已保留。"
                : $"GLB 已导入为新角色「{imported.Name}」。可独立预览，或设为当前角色。";
            ModelRightsConfirmedCheckBox.IsChecked = false;

            if (replaceSelected && string.Equals(imported.Id, _getActiveAvatarId(), StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    await _refreshActiveAvatarModel(imported.Id);
                    StatusText.Text += " 当前桌宠已重新加载模型。";
                }
                catch (Exception refreshException)
                {
                    AppLogger.Log("Unable to reload the active desktop avatar after replacing its GLB model.", refreshException);
                    StatusText.Text += " 当前桌宠将在下次切换角色或重启后加载新模型。";
                }
            }
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to import or replace a local GLB avatar model.", exception);
            StatusText.Text = exception.Message;
            WpfMessageBox.Show(this, exception.Message, "GLB 导入失败",
                WpfMessageBoxButton.OK, WpfMessageBoxImage.Error);
        }
    }

    private async void Preview3D_Click(object sender, RoutedEventArgs e)
    {
        if (AvatarListBox.SelectedItem is not AvatarProfile selected) return;
        var modelPath = _catalog.ResolveModelPath(selected.Id);
        if (string.IsNullOrWhiteSpace(modelPath))
        {
            StatusText.Text = "找不到已导入的 GLB 文件。";
            return;
        }

        var preview = new ThreeDPreviewWindow(modelPath, _catalog.AvatarsDirectory, _catalog, selected.Id)
        {
            Owner = this
        };
        var saved = preview.ShowDialog() == true;
        RefreshAvatars(selected.Id);
        if (saved)
        {
            var updatedAvatar = _catalog.GetAvatar(selected.Id);
            if (updatedAvatar is not null)
            {
                try
                {
                    await _applyAvatarModelTransform(selected.Id, updatedAvatar.ModelTransform, updatedAvatar.RigProfile);
                }
                catch (Exception exception)
                {
                    AppLogger.Log("Unable to update the active production renderer after saving its Transform.", exception);
                    StatusText.Text = "设置已保存；当前桌宠将在下次初始化时应用该 Transform。";
                }
            }
        }
    }

    private static void ValidateImageCanBeDecoded(string imagePath)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
        bitmap.DecodePixelWidth = 256;
        bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
    }

    private void SetActive_Click(object sender, RoutedEventArgs e)
    {
        if (AvatarListBox.SelectedItem is not AvatarProfile selected)
        {
            return;
        }

        ApplyAvatar(selected.Id);
    }

    private void RestoreDefault_Click(object sender, RoutedEventArgs e)
    {
        ApplyAvatar(AvatarCatalogService.DefaultAvatarId);
    }

    private void ApplyAvatar(string avatarId)
    {
        var result = _setActiveAvatar(avatarId);
        if (!result.Success)
        {
            StatusText.Text = "角色图片或模型不可用，无法切换。";
            return;
        }

        StatusText.Text = result.Saved
            ? "角色已切换，选择会在下次启动时保留。"
            : "角色已切换，但保存失败；请检查本地日志。";

        RefreshAvatars(avatarId);
    }

    private void EditPersona_Click(object sender, RoutedEventArgs e)
    {
        if (AvatarListBox.SelectedItem is not AvatarProfile selected)
        {
            return;
        }

        var editor = new PersonaEditorWindow(_catalog, selected)
        {
            Owner = this
        };

        if (editor.ShowDialog() == true)
        {
            RefreshAvatars(selected.Id);
            var updatedAvatar = _catalog.GetAvatar(selected.Id);
            StatusText.Text = updatedAvatar is null
                ? "角色资料已保存。"
                : $"「{updatedAvatar.Name}」的管理资料与宠物昵称已保存。";
        }
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (AvatarListBox.SelectedItem is not AvatarProfile selected || selected.IsBuiltIn)
        {
            return;
        }

        var answer = WpfMessageBox.Show(
            this,
            $"确定删除本地角色「{selected.Name}」吗？此操作会删除该角色复制到本机的图片和/或 3D 模型文件。",
            "删除角色",
            WpfMessageBoxButton.YesNo,
            WpfMessageBoxImage.Warning);

        if (answer != WpfMessageBoxResult.Yes)
        {
            return;
        }

        var result = _deleteAvatar(selected.Id);
        if (!result.Success)
        {
            StatusText.Text = "删除失败，角色清单未发生变化。";
            return;
        }

        StatusText.Text = result.Saved
            ? "角色已删除。"
            : "角色已删除，但当前角色设置保存失败；下次启动将自动恢复比熊。";

        RefreshAvatars();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
