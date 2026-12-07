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

    public AvatarManagerWindow(
        AvatarCatalogService catalog,
        Func<string, (bool Success, bool Saved)> setActiveAvatar,
        Func<string, (bool Success, bool Saved)> deleteAvatar,
        Func<string> getActiveAvatarId,
        Func<string, AvatarModelTransform, AvatarRigProfile?, Task> applyAvatarModelTransform)
    {
        InitializeComponent();

        _catalog = catalog;
        _setActiveAvatar = setActiveAvatar;
        _deleteAvatar = deleteAvatar;
        _getActiveAvatarId = getActiveAvatarId;
        _applyAvatarModelTransform = applyAvatarModelTransform;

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

    private void ImportModel_Click(object sender, RoutedEventArgs e)
    {
        if (ModelRightsConfirmedCheckBox.IsChecked != true)
        {
            StatusText.Text = "导入前请确认你拥有模型使用权或已获得作者授权。";
            return;
        }

        var dialog = new WpfOpenFileDialog
        {
            Title = "选择要导入的单文件 GLB 2.0 模型",
            Filter = "GLB 2.0 模型 (*.glb)|*.glb",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;

        var name = AvatarNameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
            name = Path.GetFileNameWithoutExtension(dialog.FileName);
        var species = (SpeciesComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "custom";

        try
        {
            var importer = new GlbAvatarImportService(_catalog, AppLogger.Log);
            AvatarProfile imported;
            try
            {
                imported = importer.Import(dialog.FileName, name, species, ModelLicenseTextBox.Text);
            }
            catch (GlbResourceWarningException warning)
            {
                var prompt = warning.Inspection.WarningMessage + "\n\n" +
                    warning.Inspection.MetricsSummary +
                    "\n\n模型已通过安全检查，但可能增加桌宠的内存和显卡负担。仍要继续导入吗？";
                if (WpfMessageBox.Show(
                    this, prompt, "模型资源较大",
                    WpfMessageBoxButton.YesNo, WpfMessageBoxImage.Warning) != WpfMessageBoxResult.Yes)
                {
                    StatusText.Text = "已取消导入；未创建角色记录。";
                    return;
                }

                imported = importer.Import(
                    dialog.FileName, name, species, ModelLicenseTextBox.Text,
                    allowResourceWarnings: true);
            }

            AvatarNameTextBox.Text = imported.Name;
            RefreshAvatars(imported.Id);
            StatusText.Text = "GLB 已保存。可独立预览，或设为当前角色。没有专属图片时使用比熊备用图片。";
            ModelRightsConfirmedCheckBox.IsChecked = false;
        }
        catch (Exception exception)
        {
            AppLogger.Log("Unable to import a local GLB avatar model.", exception);
            StatusText.Text = exception.Message;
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
