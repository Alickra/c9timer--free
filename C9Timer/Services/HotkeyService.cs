using NHotkey.WinUI;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace C9Timer.Services;

/// <summary>
/// 全局热键服务
/// </summary>
public class HotkeyService
{
    private static HotkeyService? _instance;
    public static HotkeyService Instance => _instance ??= new HotkeyService();

    private readonly Dictionary<string, Action> _callbacks = new();

    private HotkeyService() { }

    /// <summary>
    /// 注册全局热键
    /// </summary>
    public void RegisterHotkey(string name, VirtualKey key, VirtualKeyModifiers modifiers, Action callback)
    {
        try
        {
            // 创建键盘加速器
            var accelerator = new KeyboardAccelerator
            {
                Key = key,
                Modifiers = modifiers
            };

            // 保存回调
            _callbacks[name] = callback;

            // 注册热键
            HotkeyManager.Current.AddOrReplace(name, accelerator, OnHotkeyPressed);
            
            System.Diagnostics.Debug.WriteLine($"热键注册成功: {name} - {key} + {modifiers}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"注册热键失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 热键按下事件处理
    /// </summary>
    private void OnHotkeyPressed(object? sender, NHotkey.HotkeyEventArgs e)
    {
        try
        {
            if (_callbacks.TryGetValue(e.Name, out var callback))
            {
                callback?.Invoke();
                e.Handled = true;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"热键回调执行失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 取消注册热键
    /// </summary>
    public void UnregisterHotkey(string name)
    {
        try
        {
            HotkeyManager.Current.Remove(name);
            _callbacks.Remove(name);
            System.Diagnostics.Debug.WriteLine($"取消注册热键: {name}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"取消注册热键失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 取消所有热键
    /// </summary>
    public void UnregisterAll()
    {
        try
        {
            foreach (var name in _callbacks.Keys.ToList())
            {
                HotkeyManager.Current.Remove(name);
            }
            _callbacks.Clear();
            System.Diagnostics.Debug.WriteLine("已取消所有热键");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"取消所有热键失败: {ex.Message}");
        }
    }
}
