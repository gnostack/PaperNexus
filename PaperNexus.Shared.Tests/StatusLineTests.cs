using PaperNexus.ViewModels;
using Xunit;

namespace PaperNexus.Tests;

// How long each line stays and what takes a failure away (issue #278).
public class StatusLineTests : IDisposable
{
    private const string Failed = "Could not delete the source.";
    private const int Short = 30;

    private readonly StatusLine _line = new();

    public void Dispose() => _line.Dispose();

    [Fact]
    public async Task WhatWorkedGoesByItself()
    {
        _line.Show("Settings saved.", StatusTone.Success, ActionStart.Now(), durationMs: Short);
        Assert.True(_line.IsShown);
        Assert.False(_line.CanClose);

        await WaitUntilGoneAsync();
    }

    [Fact]
    public async Task AWorkingLineHoldsUntilTheNext()
    {
        var started = ActionStart.Now();
        _line.Show("Downloading...", StatusTone.Neutral, started, hold: true, durationMs: Short);
        await Task.Delay(Short * 5);
        Assert.Equal("Downloading...", _line.Message);
        Assert.False(_line.CanClose);

        _line.Show("Download complete.", StatusTone.Success, started);

        Assert.Equal("Download complete.", _line.Message);
    }

    [Fact]
    public async Task AFailureStays_AndCanBeClosed()
    {
        _line.Show(Failed, StatusTone.Error, ActionStart.Now(), durationMs: Short);
        await Task.Delay(Short * 5);
        Assert.Equal(Failed, _line.Message);
        Assert.True(_line.CanClose);

        _line.Clear();

        Assert.False(_line.IsShown);
        Assert.False(_line.CanClose);
    }

    // The desktop's "held" failures used to vanish with the clock of the line before them.
    [Fact]
    public async Task AFailureIsNotClearedByTheClockOfTheLineBefore()
    {
        _line.Show("Settings saved.", StatusTone.Success, ActionStart.Now(), durationMs: Short);
        _line.ShowFailure(Failed);

        await Task.Delay(Short * 5);

        Assert.Equal(Failed, _line.Message);
    }

    [Fact]
    public void ALaterActionsResultTakesTheFailuresPlace()
    {
        _line.ShowFailure(Failed);

        _line.Show("Settings saved.", StatusTone.Success, ActionStart.Now());

        Assert.Equal("Settings saved.", _line.Message);
        Assert.True(_line.IsSuccess);
    }

    [Theory]
    [InlineData(StatusTone.Success)]
    [InlineData(StatusTone.Neutral)]
    public void AnEarlierActionsResultLeavesTheFailure(StatusTone tone)
    {
        var download = ActionStart.Now();
        _line.Show("Downloading...", StatusTone.Neutral, download, hold: true);
        _line.ShowFailure(Failed);

        _line.Show("Download complete.", tone, download);

        Assert.Equal(Failed, _line.Message);
        Assert.True(_line.IsError);
    }

    [Fact]
    public void AnEarlierActionsResultShowsOnceTheFailureIsClosed()
    {
        var download = ActionStart.Now();
        _line.ShowFailure(Failed);
        _line.Clear();

        _line.Show("Download complete.", StatusTone.Success, download);

        Assert.Equal("Download complete.", _line.Message);
    }

    [Fact]
    public void AResultNobodyAskedForNeverTakesAFailureAway_ButShowsOtherwise()
    {
        _line.Show("3 images loaded.", StatusTone.Success, ActionStart.ByItself);
        Assert.Equal("3 images loaded.", _line.Message);
        _line.ShowFailure(Failed);

        _line.Show("3 images loaded.", StatusTone.Success, ActionStart.ByItself);

        Assert.Equal(Failed, _line.Message);
    }

    // Also when the failed action started first: a failure is never dropped.
    [Fact]
    public void TheNewestFailureReplacesTheOneBefore()
    {
        var download = ActionStart.Now();
        _line.ShowFailure(Failed);

        _line.Show("Could not finish the download.", StatusTone.Error, download);

        Assert.Equal("Could not finish the download.", _line.Message);
        Assert.True(_line.CanClose);
    }

    [Fact]
    public void TheSameFailureAgainSaysSo()
    {
        var again = 0;
        _line.ShownAgain += () => again++;
        _line.ShowFailure(Failed);
        Assert.Equal(0, again);

        _line.ShowFailure(Failed);
        Assert.Equal(1, again);

        _line.Clear();
        _line.ShowFailure(Failed);
        Assert.Equal(1, again);
    }

    [Fact]
    public void AnActionWithNoLineThatWorked_TakesOnlyAnEarlierFailureAway()
    {
        var before = ActionStart.Now();
        _line.ShowFailure(Failed);
        _line.ActionWorked(before);
        Assert.Equal(Failed, _line.Message);

        _line.ActionWorked(ActionStart.Now());
        Assert.False(_line.IsShown);

        _line.Show("Downloading...", StatusTone.Neutral, ActionStart.Now(), hold: true);
        _line.ActionWorked(ActionStart.Now());
        Assert.Equal("Downloading...", _line.Message);
    }

    [Fact]
    public void ALineNoLongerTrueGoes_AndNoOther()
    {
        _line.ShowFailure(Failed);
        _line.Clear("Another line.");
        _line.Clear(null);
        Assert.Equal(Failed, _line.Message);

        _line.Clear(Failed);

        Assert.False(_line.IsShown);
    }

    // The phone's Current tab, until its lines are decided.
    [Fact]
    public async Task ALineWhoseFailuresDoNotStay_ClearsThem_AndShowsEveryResult()
    {
        using var line = new StatusLine(failuresStay: false);
        var before = ActionStart.Now();
        line.Show(Failed, StatusTone.Error, ActionStart.Now(), durationMs: Short);
        Assert.False(line.CanClose);
        line.Show("Added to favorites.", StatusTone.Success, before, durationMs: Short);
        Assert.Equal("Added to favorites.", line.Message);

        line.Show(Failed, StatusTone.Error, ActionStart.Now(), durationMs: Short);
        await WaitUntilGoneAsync(line);
    }

    [Fact]
    public void ALineShownAfterItsOwnerIsGoneIsHarmless()
    {
        _line.Dispose();

        var error = Record.Exception(() => _line.Show("Settings saved.", StatusTone.Success, ActionStart.Now(), durationMs: 1));

        Assert.Null(error);
    }

    private async Task WaitUntilGoneAsync(StatusLine? line = null)
    {
        line ??= _line;
        await TestHelpers.WaitUntilAsync(() => Task.FromResult(!line.IsShown));
        Assert.False(line.IsShown);
    }
}
