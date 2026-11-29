using System;

namespace BichonDesktopPet.Core.Services;

public enum CareControlAction { Pause, Resume }

public static class CareControlCommand
{
    public static CareControlAction? Recognize(string? text) =>
        (text ?? "").Trim().TrimEnd('。','！','!') switch
        {
            "现在先别打扰我" or "暂时不要提醒我" or "我现在很忙先别打扰我" or "暂停主动提醒" or "开启免打扰" => CareControlAction.Pause,
            "现在可以提醒我了" or "现在可以打扰我了" or "恢复主动提醒" or "关闭免打扰" => CareControlAction.Resume,
            _ => null
        };

    public static DateTimeOffset? Apply(CareControlAction action, DateTimeOffset now) =>
        action == CareControlAction.Pause ? now.AddHours(2) : null;
}
