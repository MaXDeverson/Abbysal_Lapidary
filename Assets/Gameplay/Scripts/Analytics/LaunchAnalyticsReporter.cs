using Game.Analytics;

/// <summary>
/// Reports every launch of the game, as a design event on <c>Game:Launch</c> and a progression complete on
/// <c>Game_Launch</c>, both with which launch it is. <see cref="GameBoot"/> calls it once the consent platform has
/// answered.
/// </summary>
/// <remarks>
/// <para>
/// The launches are counted in <see cref="IAnalyticsStorage"/>, so the count survives restarts of the app.
/// <c>first_launch</c> marks the launch that started the count.
/// </para>
/// <para>
/// The progression is there for funnels: GameAnalytics lets only progression events into a progression funnel. It is a
/// complete, not a start — the launch is over by the time it is reported, and a start that nothing completes reads as
/// an abandoned progression.
/// </para>
/// </remarks>
public sealed class LaunchAnalyticsReporter
{
    private const string LaunchesKey = "launches";

    private const string GameLaunch = "game_launch";
    private const string GameLaunchComplete = "game_launch_complete";
    private const string LaunchParameter = "launch";
    private const string FirstLaunchParameter = "first_launch";

    private readonly IAnalytics _analytics;
    private readonly IAnalyticsStorage _storage;

    public LaunchAnalyticsReporter(IAnalytics analytics, IAnalyticsStorage storage)
    {
        _analytics = analytics;
        _storage = storage;
    }

    public void ReportLaunch()
    {
        int launch = _storage.GetInt(LaunchesKey) + 1;
        _storage.SetInt(LaunchesKey, launch);

        _analytics.Track(DescribeLaunch(AnalyticsEvent.Design(GameLaunch, "Game", "Launch"), launch));
        _analytics.Track(DescribeLaunch(
            AnalyticsEvent.Progression(GameLaunchComplete, ProgressionStatus.Complete, "Game_Launch"),
            launch));
    }

    private static AnalyticsEventBuilder DescribeLaunch(AnalyticsEventBuilder builder, int launch)
    {
        return builder
            .With(LaunchParameter, launch)
            .With(FirstLaunchParameter, launch == 1);
    }
}
