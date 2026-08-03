using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Controls;
using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using RemotePlayDuplicator.Models;
using RemotePlayDuplicator.Services;
using RemotePlayDuplicator.UI;

namespace RemotePlayDuplicator
{
    /// <summary>
    /// Duplicates game entries, and bulk-creates remote-play copies from one template.
    /// </summary>
    public class RemotePlayDuplicator : GenericPlugin
    {
        private const string MenuSection = "Remote Play Duplicator";
        private const string DialogCaption = "Remote Play Duplicator";

        private static readonly ILogger logger = LogManager.GetLogger();

        private readonly SettingsViewModel settings;
        private readonly GameCloneService cloneService;
        private readonly IBadgeLedger badgeLedger;
        private readonly CoverBadgeService badgeService;

        public override Guid Id { get; } = Guid.Parse("8133c73f-d33b-4dab-9fb3-c72d520f9856");

        public RemotePlayDuplicator(IPlayniteAPI api) : base(api)
        {
            settings = new SettingsViewModel(this);
            Properties = new GenericPluginProperties { HasSettings = true };

            cloneService = new GameCloneService(
                new PlayniteMediaStore(api.Database, logger),
                new ReferenceService(api.Database));

            var userData = GetPluginUserDataPath();
            badgeLedger = new BadgeLedger(Path.Combine(userData, "badge-ledger.json"), logger);
            badgeService = new CoverBadgeService(
                new SystemDrawingImageCodec(),
                new PlayniteCoverMediaGateway(api, logger),
                badgeLedger,
                new BadgeAssetProvider(
                    Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? userData, "Resources"),
                    settings.Settings.GetBadgeOverride),
                Path.Combine(userData, "original-covers"));
        }

        public override ISettings GetSettings(bool firstRunSettings)
        {
            return settings;
        }

        public override UserControl GetSettingsView(bool firstRunSettings)
        {
            return new SettingsView(settings);
        }

        /// <summary>
        /// Playnite rebuilds menu items every time the menu opens, so this only inspects the
        /// selection. All real work happens in the clicked action.
        /// </summary>
        public override IEnumerable<GameMenuItem> GetGameMenuItems(GetGameMenuItemsArgs args)
        {
            if (args.Games == null || args.Games.Count == 0)
            {
                yield break;
            }

            yield return new GameMenuItem
            {
                Description = args.Games.Count == 1
                    ? "Duplicate game..."
                    : $"Duplicate {args.Games.Count} games...",
                MenuSection = MenuSection,
                Action = a => SafeRun(() => DuplicateGames(a.Games))
            };

            // Bulk creation needs a single unambiguous template.
            if (args.Games.Count == 1)
            {
                yield return new GameMenuItem
                {
                    Description = "Create remote-play copies...",
                    MenuSection = MenuSection,
                    Action = a => SafeRun(() => BulkCreate(a.Games[0]))
                };
            }

            yield return new GameMenuItem
            {
                Description = "Apply Remote Play cover badges",
                MenuSection = MenuSection,
                Action = a => SafeRun(() => ApplyBadges(a.Games, regenerate: false))
            };

            yield return new GameMenuItem
            {
                Description = "Regenerate Remote Play cover badges",
                MenuSection = MenuSection + "|Advanced",
                Action = a => SafeRun(() => ApplyBadges(a.Games, regenerate: true))
            };
        }

        // ---------------------------------------------------------------- single duplicate

        private void DuplicateGames(List<Game> templates)
        {
            if (templates == null || templates.Count == 0)
            {
                return;
            }

            var rules = settings.Settings.SingleDuplicateDefaults ?? CopyRules.SingleDuplicateDefaults();

            if (templates.Count == 1)
            {
                DuplicateOne(templates[0], rules);
                return;
            }

            var confirm = PlayniteApi.Dialogs.ShowMessage(
                $"Create a copy of each of the {templates.Count} selected games?",
                DialogCaption,
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);
            if (confirm != System.Windows.MessageBoxResult.Yes)
            {
                return;
            }

            var result = CreateClones(
                templates.Select(t => new KeyValuePair<Game, string>(t, t.Name + " (Copy)")).ToList(),
                rules,
                null);
            ReportResult(result);
        }

        private void DuplicateOne(Game template, CopyRules rules)
        {
            var prompt = PlayniteApi.Dialogs.SelectString(
                "New game name", "Duplicate game", template.Name + " (Copy)");
            if (!prompt.Result)
            {
                return;
            }

            var name = (prompt.SelectedString ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                PlayniteApi.Dialogs.ShowErrorMessage("The name cannot be blank.", DialogCaption);
                return;
            }

            if (settings.Settings.WarnWhenNameExists && NameExists(name))
            {
                var choice = PlayniteApi.Dialogs.ShowMessage(
                    $"A game called \"{name}\" already exists.\n\nCreate it anyway?",
                    DialogCaption,
                    System.Windows.MessageBoxButton.YesNo,
                    System.Windows.MessageBoxImage.Warning);
                if (choice != System.Windows.MessageBoxResult.Yes)
                {
                    return;
                }
            }

            var result = CreateClones(
                new List<KeyValuePair<Game, string>> { new KeyValuePair<Game, string>(template, name) },
                rules,
                null);
            ReportResult(result);
        }

        // -------------------------------------------------------------------- bulk create

        private void BulkCreate(Game template)
        {
            var defaults = settings.Settings.BulkRemoteDefaults ?? CopyRules.BulkRemoteDefaults();
            var request = BulkCreateWindow.Show(PlayniteApi.Dialogs, template.Name, defaults);
            if (request == null)
            {
                return;
            }

            var existing = settings.Settings.WarnWhenNameExists
                ? PlayniteApi.Database.Games.Select(g => g.Name).Where(n => n != null)
                : null;
            var parsed = BulkNameParser.Parse(request.RawNames, existing);

            if (parsed.Names.Count == 0)
            {
                PlayniteApi.Dialogs.ShowErrorMessage("No usable game names were found.", DialogCaption);
                return;
            }

            if (!ConfirmBulk(parsed))
            {
                return;
            }

            var work = parsed.Names
                .Select(n => new KeyValuePair<Game, string>(template, n.Name))
                .ToList();

            BulkCreateResult result = null;
            var progress = PlayniteApi.Dialogs.ActivateGlobalProgress(
                args =>
                {
                    args.ProgressMaxValue = work.Count;
                    result = CreateClones(work, request.Rules, args);
                },
                new GlobalProgressOptions($"Creating {work.Count} games...", true)
                {
                    IsIndeterminate = false
                });

            if (progress.Error != null)
            {
                logger.Error(progress.Error, "Bulk create failed.");
                PlayniteApi.Dialogs.ShowErrorMessage(
                    "Creating games failed:\n\n" + progress.Error.Message, DialogCaption);
                return;
            }

            if (result == null)
            {
                return;
            }

            result.SkippedLines = parsed.SkippedLines;
            result.ExistingInLibraryCount = parsed.ExistingInLibraryCount;
            ReportResult(result);
        }

        private bool ConfirmBulk(ParseResult parsed)
        {
            var warnings = new List<string>();
            if (parsed.DuplicateInInputCount > 0)
            {
                warnings.Add($"{parsed.DuplicateInInputCount} name(s) appear more than once in your list.");
            }

            if (parsed.ExistingInLibraryCount > 0)
            {
                warnings.Add($"{parsed.ExistingInLibraryCount} name(s) already exist in your library.");
            }

            if (warnings.Count == 0)
            {
                return true;
            }

            var message = new StringBuilder();
            message.AppendLine($"About to create {parsed.Names.Count} games.");
            message.AppendLine();
            foreach (var warning in warnings)
            {
                message.AppendLine(warning);
            }

            message.AppendLine();
            message.Append("Continue?");

            return PlayniteApi.Dialogs.ShowMessage(
                message.ToString(),
                DialogCaption,
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning) == System.Windows.MessageBoxResult.Yes;
        }

        // ------------------------------------------------------------------- cover badges

        /// <summary>
        /// Composites Remote Play badges onto the selected games' covers.
        /// </summary>
        /// <remarks>
        /// A separate, deliberate action rather than something chained onto creation. No public
        /// SDK API triggers a metadata download, so there is no supported moment to hook —
        /// the user runs Playnite's own download, then invokes this once covers exist.
        /// </remarks>
        private void ApplyBadges(List<Game> games, bool regenerate)
        {
            if (games == null || games.Count == 0)
            {
                return;
            }

            // Games created before a platform was chosen, or games that were never created by
            // this add-on at all, have nothing recorded. Ask once and apply to all of them.
            var unrecorded = games
                .Where(g => (badgeLedger.Get(g.Id)?.Platform ?? RemotePlayPlatform.None) == RemotePlayPlatform.None)
                .ToList();

            var fallback = RemotePlayPlatform.None;
            if (unrecorded.Count > 0)
            {
                if (!TryPromptForPlatform(unrecorded.Count, games.Count, out fallback))
                {
                    return;
                }
            }

            badgeService.FitPolicy = settings.Settings.BadgeFitPolicy;

            var outcomes = new List<BadgeOutcome>();
            var progress = PlayniteApi.Dialogs.ActivateGlobalProgress(
                args =>
                {
                    args.ProgressMaxValue = games.Count;
                    for (var i = 0; i < games.Count; i++)
                    {
                        if (args.CancelToken.IsCancellationRequested)
                        {
                            break;
                        }

                        var game = games[i];
                        args.Text = $"Badging {game.Name}... ({i + 1}/{games.Count})";

                        try
                        {
                            outcomes.Add(badgeService.Apply(game, fallback, regenerate));
                        }
                        catch (Exception ex)
                        {
                            // Per-game failures must never abort the batch.
                            logger.Error(ex, $"Badging \"{game.Name}\" failed.");
                            outcomes.Add(new BadgeOutcome
                            {
                                GameId = game.Id,
                                GameName = game.Name,
                                Status = BadgeStatus.Failed,
                                Detail = ex.Message
                            });
                        }

                        args.CurrentProgressValue = i + 1;
                    }
                },
                new GlobalProgressOptions($"Applying Remote Play badges to {games.Count} game(s)...", true)
                {
                    IsIndeterminate = false
                });

            if (progress.Error != null)
            {
                logger.Error(progress.Error, "Badge run failed.");
                PlayniteApi.Dialogs.ShowErrorMessage(
                    "Applying badges failed:\n\n" + progress.Error.Message, DialogCaption);
                return;
            }

            ReportBadgeOutcomes(outcomes);
        }

        private bool TryPromptForPlatform(int unrecordedCount, int totalCount, out RemotePlayPlatform platform)
        {
            platform = RemotePlayPlatform.None;

            var xbox = new MessageBoxOption("Xbox", true, false);
            var playstation = new MessageBoxOption("PlayStation", false, false);
            var cancel = new MessageBoxOption("Cancel", false, true);

            var subject = unrecordedCount == totalCount
                ? $"{totalCount} selected game(s) have"
                : $"{unrecordedCount} of {totalCount} selected game(s) have";

            var choice = PlayniteApi.Dialogs.ShowMessage(
                $"{subject} no Remote Play platform recorded.\n\nWhich badge should they get?",
                DialogCaption,
                System.Windows.MessageBoxImage.Question,
                new List<MessageBoxOption> { xbox, playstation, cancel });

            if (choice == xbox)
            {
                platform = RemotePlayPlatform.Xbox;
                return true;
            }

            if (choice == playstation)
            {
                platform = RemotePlayPlatform.PlayStation;
                return true;
            }

            return false;
        }

        private void ReportBadgeOutcomes(List<BadgeOutcome> outcomes)
        {
            if (outcomes.Count == 0)
            {
                return;
            }

            var badged = outcomes.Count(o => o.Status == BadgeStatus.Badged);
            var failed = outcomes.Where(o => o.Status == BadgeStatus.Failed).ToList();
            var skipped = outcomes.Where(o => o.Status != BadgeStatus.Badged && o.Status != BadgeStatus.Failed).ToList();

            logger.Info($"Badging: {badged} applied, {skipped.Count} skipped, {failed.Count} failed.");

            var message = new StringBuilder();
            message.AppendLine($"Applied badges to {badged} of {outcomes.Count} game(s).");

            if (skipped.Count > 0)
            {
                message.AppendLine();
                message.AppendLine($"Skipped {skipped.Count}:");
                foreach (var group in skipped.GroupBy(o => o.Status))
                {
                    message.AppendLine($"  {DescribeSkip(group.Key)}: {group.Count()}");
                    foreach (var item in group.Take(3))
                    {
                        message.AppendLine($"    {item.GameName} — {item.Detail}");
                    }

                    if (group.Count() > 3)
                    {
                        message.AppendLine($"    ...and {group.Count() - 3} more");
                    }
                }
            }

            if (failed.Count > 0)
            {
                message.AppendLine();
                message.AppendLine($"Failed {failed.Count} (covers left untouched):");
                foreach (var item in failed.Take(5))
                {
                    message.AppendLine($"  {item.GameName} — {item.Detail}");
                }

                if (failed.Count > 5)
                {
                    message.AppendLine($"  ...and {failed.Count - 5} more (see playnite.log)");
                }
            }

            if (badged == 0 && failed.Count > 0)
            {
                PlayniteApi.Dialogs.ShowErrorMessage(message.ToString(), DialogCaption);
                return;
            }

            PlayniteApi.Dialogs.ShowMessage(message.ToString(), DialogCaption);
        }

        private static string DescribeSkip(BadgeStatus status)
        {
            switch (status)
            {
                case BadgeStatus.SkippedNoPlatform: return "no platform recorded";
                case BadgeStatus.SkippedNoCover: return "no local cover yet";
                case BadgeStatus.SkippedAlreadyBadged: return "already badged";
                case BadgeStatus.SkippedIneligibleCover: return "cover not the expected size";
                default: return status.ToString();
            }
        }

        // ------------------------------------------------------------------------- engine

        /// <summary>
        /// Clones and adds each (template, name) pair.
        /// </summary>
        /// <remarks>
        /// Each row is added inside the loop rather than batched at the end, so a failure on
        /// one row leaves every earlier row intact and recorded. The buffered update still
        /// keeps the UI from churning per game.
        /// </remarks>
        private BulkCreateResult CreateClones(
            List<KeyValuePair<Game, string>> work,
            CopyRules rules,
            GlobalProgressActionArgs progress)
        {
            var result = new BulkCreateResult();

            using (PlayniteApi.Database.Games.BufferedUpdate())
            {
                for (var i = 0; i < work.Count; i++)
                {
                    if (progress != null && progress.CancelToken.IsCancellationRequested)
                    {
                        result.Canceled = true;
                        break;
                    }

                    var template = work[i].Key;
                    var name = work[i].Value;

                    try
                    {
                        var clone = cloneService.CreateClone(template, name, rules);
                        PlayniteApi.Database.Games.Add(clone);
                        result.CreatedIds.Add(clone.Id);
                        result.CreatedNames.Add(clone.Name);

                        // Remember the platform now; the badge can only be applied later,
                        // once a metadata download has given the entry a cover.
                        if (rules.RemotePlayPlatform != RemotePlayPlatform.None)
                        {
                            badgeLedger.SetPlatform(clone.Id, rules.RemotePlayPlatform);
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.Error(ex, $"Failed to create \"{name}\".");
                        result.Failures.Add(new CreateFailure { Name = name, Reason = ex.Message });
                    }

                    if (progress != null)
                    {
                        progress.CurrentProgressValue = i + 1;
                        progress.Text = $"Creating {name}... ({i + 1}/{work.Count})";
                    }
                }
            }

            logger.Info($"Created {result.CreatedCount} game(s), {result.Failures.Count} failure(s).");
            return result;
        }

        // ------------------------------------------------------------------------ results

        private void ReportResult(BulkCreateResult result)
        {
            if (result.CreatedCount == 0)
            {
                var failed = result.Failures.Count > 0
                    ? "Nothing was created.\n\n" + FormatFailures(result)
                    : "Nothing was created.";
                PlayniteApi.Dialogs.ShowErrorMessage(failed, DialogCaption);
                return;
            }

            if (settings.Settings.SelectCreatedGames)
            {
                // No public SDK API triggers a metadata download, so the best we can do is put
                // the new entries under the user's cursor, one menu click from the built-in one.
                try
                {
                    PlayniteApi.MainView.SwitchToLibraryView();
                    PlayniteApi.MainView.SelectGames(result.CreatedIds);
                }
                catch (Exception ex)
                {
                    logger.Warn(ex, "Could not select the created games.");
                }
            }

            var message = new StringBuilder();
            message.AppendLine(result.CreatedCount == 1
                ? $"Created \"{result.CreatedNames[0]}\"."
                : $"Created {result.CreatedCount} games.");

            if (result.Canceled)
            {
                message.AppendLine("Cancelled before the rest were created.");
            }

            if (result.SkippedLines > 0)
            {
                message.AppendLine($"Skipped {result.SkippedLines} blank or comment line(s).");
            }

            if (result.ExistingInLibraryCount > 0)
            {
                message.AppendLine($"{result.ExistingInLibraryCount} name(s) already existed and were created anyway.");
            }

            if (result.Failures.Count > 0)
            {
                message.AppendLine();
                message.Append(FormatFailures(result));
            }

            message.AppendLine();
            message.Append("Next: run Library > Download metadata... on the selected entries.");

            var undo = new MessageBoxOption("Undo", false, false);
            var close = new MessageBoxOption("Close", true, true);
            var choice = PlayniteApi.Dialogs.ShowMessage(
                message.ToString(),
                DialogCaption,
                System.Windows.MessageBoxImage.Information,
                new List<MessageBoxOption> { undo, close });

            if (choice == undo)
            {
                Undo(result);
            }
        }

        /// <summary>
        /// Removes exactly the entries this run created.
        /// </summary>
        /// <remarks>
        /// Safe only because every clone owns its artwork — Playnite physically deletes a
        /// game's media files on remove, so undoing a run that shared paths with the template
        /// would destroy the template's artwork too.
        /// </remarks>
        private void Undo(BulkCreateResult result)
        {
            var removed = 0;
            try
            {
                using (PlayniteApi.Database.Games.BufferedUpdate())
                {
                    foreach (var id in result.CreatedIds)
                    {
                        if (PlayniteApi.Database.Games.Remove(id))
                        {
                            removed++;
                        }

                        // Don't leave orphaned badge state behind for a game that's gone.
                        badgeLedger.Remove(id);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Error(ex, "Undo failed.");
                PlayniteApi.Dialogs.ShowErrorMessage(
                    $"Undo failed after removing {removed} entries:\n\n{ex.Message}", DialogCaption);
                return;
            }

            logger.Info($"Undo removed {removed} game(s).");
            PlayniteApi.Dialogs.ShowMessage($"Removed {removed} created entries.", DialogCaption);
        }

        private static string FormatFailures(BulkCreateResult result)
        {
            var text = new StringBuilder();
            text.AppendLine($"{result.Failures.Count} failed:");
            foreach (var failure in result.Failures.Take(10))
            {
                text.AppendLine($"  {failure.Name}: {failure.Reason}");
            }

            if (result.Failures.Count > 10)
            {
                text.AppendLine($"  ...and {result.Failures.Count - 10} more (see playnite.log).");
            }

            return text.ToString();
        }

        private bool NameExists(string name)
        {
            return PlayniteApi.Database.Games.Any(
                g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Menu actions run on the UI thread; an escaping exception would surface as an
        /// unhelpful Playnite crash dialog rather than something actionable.
        /// </summary>
        private void SafeRun(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                logger.Error(ex, "Unhandled error in menu action.");
                PlayniteApi.Dialogs.ShowErrorMessage(
                    "Something went wrong:\n\n" + ex.Message + "\n\nSee playnite.log for details.",
                    DialogCaption);
            }
        }
    }
}
