using System;
using BepInEx.Configuration;

#pragma warning disable 0169, 0414, 0649
internal sealed class ConfigurationManagerAttributes
{
    public Action<ConfigEntryBase> CustomDrawer;
    public bool? HideDefaultButton;
    public bool? HideSettingName;
    public int? Order;
    public bool? IsAdvanced;
    public bool? ReadOnly;
}
#pragma warning restore 0169, 0414, 0649
