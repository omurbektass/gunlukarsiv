using System.Windows.Input;
using GunlukArsiv.Services;

namespace GunlukArsiv.Tests;

public class TypewriterModeTrackerTests
{
    private static readonly DateTime T0 = new(2026, 12, 13, 10, 0, 0);

    private static (TypewriterModeTracker Tracker, List<string> Events) Create()
    {
        var events = new List<string>();
        var tracker = new TypewriterModeTracker { Enabled = true, IdleTimeout = TimeSpan.FromSeconds(10) };
        tracker.Entered += (_, _) => events.Add("enter");
        tracker.Exited += (_, _) => events.Add("exit");
        return (tracker, events);
    }

    [Fact]
    public void Typing_Enters_Once()
    {
        var (tracker, events) = Create();
        tracker.NotifyTyping(T0);
        tracker.NotifyTyping(T0.AddSeconds(1));
        Assert.True(tracker.IsActive);
        Assert.Equal(["enter"], events);
    }

    [Fact]
    public void Tick_BeforeTimeout_StaysActive()
    {
        var (tracker, events) = Create();
        tracker.NotifyTyping(T0);
        tracker.Tick(T0.AddSeconds(9.9));
        Assert.True(tracker.IsActive);
        Assert.Equal(["enter"], events);
    }

    [Fact]
    public void Tick_AfterTimeout_Exits()
    {
        var (tracker, events) = Create();
        tracker.NotifyTyping(T0);
        tracker.Tick(T0.AddSeconds(10));
        tracker.Tick(T0.AddSeconds(11));
        Assert.False(tracker.IsActive);
        Assert.Equal(["enter", "exit"], events);
    }

    [Fact]
    public void TypingResetsTimer()
    {
        var (tracker, _) = Create();
        tracker.NotifyTyping(T0);
        tracker.NotifyTyping(T0.AddSeconds(8));
        tracker.Tick(T0.AddSeconds(15));
        Assert.True(tracker.IsActive);
        tracker.Tick(T0.AddSeconds(18));
        Assert.False(tracker.IsActive);
    }

    [Fact]
    public void Disabled_IgnoresTyping()
    {
        var (tracker, events) = Create();
        tracker.Enabled = false;
        tracker.NotifyTyping(T0);
        Assert.False(tracker.IsActive);
        Assert.Empty(events);
    }

    [Fact]
    public void Disabling_WhileActive_Exits()
    {
        var (tracker, events) = Create();
        tracker.NotifyTyping(T0);
        tracker.Enabled = false;
        Assert.False(tracker.IsActive);
        Assert.Equal(["enter", "exit"], events);
    }

    [Fact]
    public void Cancel_WhileActive_Exits_And_WhenIdle_DoesNothing()
    {
        var (tracker, events) = Create();
        tracker.Cancel();
        tracker.NotifyTyping(T0);
        tracker.Cancel();
        tracker.Cancel();
        Assert.False(tracker.IsActive);
        Assert.Equal(["enter", "exit"], events);
    }

    [Theory]
    [InlineData(Key.Enter, ModifierKeys.None, true)]
    [InlineData(Key.Back, ModifierKeys.None, true)]
    [InlineData(Key.Delete, ModifierKeys.None, true)]
    [InlineData(Key.Tab, ModifierKeys.Shift, true)]
    [InlineData(Key.V, ModifierKeys.Control, true)]
    [InlineData(Key.Left, ModifierKeys.None, false)]
    [InlineData(Key.Down, ModifierKeys.Shift, false)]
    [InlineData(Key.Home, ModifierKeys.None, false)]
    [InlineData(Key.S, ModifierKeys.Control, false)]
    [InlineData(Key.Z, ModifierKeys.Control, false)]
    [InlineData(Key.F11, ModifierKeys.None, false)]
    [InlineData(Key.Escape, ModifierKeys.None, false)]
    public void IsTypingKey(Key key, ModifierKeys modifiers, bool expected) =>
        Assert.Equal(expected, TypewriterModeTracker.IsTypingKey(key, modifiers));

    [Theory]
    [InlineData(Key.Back, 0, false)]
    [InlineData(Key.Delete, 0, false)]
    [InlineData(Key.Back, 5, true)]
    [InlineData(Key.Enter, 0, true)]
    public void IsTypingKey_OnEmptyPage_DeletingDoesNotStart(Key key, int textLength, bool expected) =>
        Assert.Equal(expected, TypewriterModeTracker.IsTypingKey(key, ModifierKeys.None, textLength));

    [Fact]
    public void TextCleared_WhileActive_Exits()
    {
        var (tracker, events) = Create();
        tracker.NotifyTyping(T0);
        tracker.NotifyTextLength(3);
        Assert.True(tracker.IsActive);
        tracker.NotifyTextLength(0);
        Assert.False(tracker.IsActive);
        Assert.Equal(["enter", "exit"], events);
    }

    [Fact]
    public void Navigation_WhileActive_ResetsTimer()
    {
        var (tracker, _) = Create();
        tracker.NotifyTyping(T0);
        tracker.NotifyNavigation(T0.AddSeconds(8));   // ok tuşlarıyla geziniyor
        tracker.Tick(T0.AddSeconds(15));
        Assert.True(tracker.IsActive);
        tracker.Tick(T0.AddSeconds(18));
        Assert.False(tracker.IsActive);
    }

    [Fact]
    public void Navigation_WhenIdle_DoesNotStart()
    {
        var (tracker, events) = Create();
        tracker.NotifyNavigation(T0);
        Assert.False(tracker.IsActive);
        Assert.Empty(events);
    }

    [Theory]
    [InlineData(Key.Left, true)]
    [InlineData(Key.Right, true)]
    [InlineData(Key.Up, true)]
    [InlineData(Key.Down, true)]
    [InlineData(Key.Home, true)]
    [InlineData(Key.End, true)]
    [InlineData(Key.PageUp, true)]
    [InlineData(Key.PageDown, true)]
    [InlineData(Key.A, false)]
    [InlineData(Key.Escape, false)]
    public void IsNavigationKey(Key key, bool expected) =>
        Assert.Equal(expected, TypewriterModeTracker.IsNavigationKey(key));
}
