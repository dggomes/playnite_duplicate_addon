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
using LibraryEntryDuplicator.Models;
using LibraryEntryDuplicator.Services;
using LibraryEntryDuplicator.UI;

namespace LibraryEntryDuplicator
{
    /// <summary>
    /// Duplicates Playnite library entries, singly or in bulk, from one template.
    /// </summary>
    public class LibraryEntryDuplicator : GenericPlugin
    {
        private const string MenuSection = "Duplicate Entry";
        private const string DialogCaption = "Library Entry Duplicator";

        private static readonly ILogger logger = LogManager.GetLogger();

        private readonly SettingsViewModel settings;
        private readonly GameCloneService cloneService;
        private readonly IBadgeLedger badgeLedger;
        private readonly CoverBadgeService badgeService;
        private readonly IReferenceResolver references;

        public override Guid Id { get; } = Guid.Parse("c8f78bcb-0f69-41fb-813b-e553a71f21f7");

        public LibraryEntryDuplicator(IPlayniteAPI api) : base(api)
        {
            settings = new SettingsViewModel(this);
            Properties = new GenericPluginProperties { HasSettings = true };

            references = new ReferenceService(api.Database);
            cloneService = new GameCloneService(
                new PlayniteMediaStore(api.Database, logger), references);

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
                    ? "Duplicate entry..."
                    : $"Duplicate {args.Games.Count} entries...",
                MenuSection = MenuSection,
                Action = a => SafeRun(() => DuplicateGames(a.Games))
            };

            yield return new GameMenuItem
            {
                Description = "Download metadata and badge covers",
                MenuSection = MenuSection,
                Action = a => SafeRun(() => FinishEntries(a.Games))
            };

            yield return new GameMenuItem
            {
                Description = "Apply cover badges",
                MenuSection = MenuSection,
                Action = a => SafeRun(() => ApplyBadges(a.Games, regenerate: false))
            };

            yield return new GameMenuItem
            {
                Description = "Switch badge platform...",
                MenuSection = MenuSection,
                Action = a => SafeRun(() => SwitchBadge(a.Games))
            };

            yield return new GameMenuItem
            {
                Description = "Regenerate cover badges",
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

            var rules = settings.Settings.ExactCopyDefaults ?? CopyRules.ExactCopyDefaults();

            if (templates.Count == 1)
            {
                DuplicateOne(templates[0], rules);
                return;
            }

            var confirm = PlayniteApi.Dialogs.ShowMessage(
                $"Create a copy of each of the {templates.Count} selected entries?",
                DialogCaption,
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);
            if (confirm != System.Windows.MessageBoxResult.Yes)
            {
                return;
            }

            var result = CreateClones(
                templates.Select(t => new KeyValuePair<Game, DuplicateEntry>(
                    t, new DuplicateEntry(t.Name + " (Copy)"))).ToList(),
                rules,
                null);
            ReportResult(result, RunPostCreation(result, rules, DefaultFinishMode()));
        }

        /// <summary>
        /// Duplicates one entry, using the same row-based dialog as bulk creation.
        /// </summary>
        /// <remarks>
        /// This used to be a loop of <c>SelectString</c> prompts. Playnite's own input window
        /// renders unthemed on some setups — white background, white text — so the add-on
        /// builds its own windows instead. Reusing the create dialog rather than writing a
        /// second one gives one prefilled row for the obvious "make me a copy" case, plus the
        /// same badge and finishing choices as everywhere else.
        /// </remarks>
        private void DuplicateOne(Game template, CopyRules rules)
        {
            var request = BulkCreateWindow.Show(
                PlayniteApi.Dialogs,
                template.Name,
                settings.Settings.DistinctEntryDefaults ?? CopyRules.DistinctEntryDefaults(),
                DefaultFinishMode(),
                windowTitle: "Duplicate entry",
                prefillName: template.Name + " (Copy)");

            if (request == null || request.Entries.Count == 0)
            {
                return;
            }

            // The dialog already drops blanks and de-duplicates within the run, so the only
            // collision left to warn about is with entries already in the library.
            if (settings.Settings.WarnWhenNameExists)
            {
                var libraryNames = new HashSet<string>(
                    PlayniteApi.Database.Games.Select(g => g.Name).Where(n => n != null),
                    StringComparer.OrdinalIgnoreCase);
                var clashes = request.Entries.Count(e => libraryNames.Contains(e.Name));

                if (clashes > 0 && !ConfirmExisting(request.Entries.Count, clashes))
                {
                    return;
                }
            }

            // No post-hoc adjustment: the dialog defaults to launch settings only and shows
            // exactly what will be copied, so whatever it returns is what the user asked for.
            var adapted = request.Rules;

            var work = request.Entries
                .Select(entry => new KeyValuePair<Game, DuplicateEntry>(template, entry))
                .ToList();

            BulkCreateResult result;
            if (work.Count == 1)
            {
                result = CreateClones(work, adapted, null);
            }
            else
            {
                BulkCreateResult batched = null;
                var progress = PlayniteApi.Dialogs.ActivateGlobalProgress(
                    args =>
                    {
                        args.ProgressMaxValue = work.Count;
                        batched = CreateClones(work, adapted, args);
                    },
                    new GlobalProgressOptions($"Creating {work.Count} entries...", true)
                    {
                        IsIndeterminate = false
                    });

                if (progress.Error != null)
                {
                    logger.Error(progress.Error, "Duplicate run failed.");
                    PlayniteApi.Dialogs.ShowErrorMessage(
                        "Creating entries failed:\n\n" + progress.Error.Message, DialogCaption);
                    return;
                }

                result = batched;
            }

            if (result != null)
            {
                ReportResult(result, RunPostCreation(result, adapted, request.Finish));
            }
        }
        private bool ConfirmExisting(int total, int existingCount)
        {
            return PlayniteApi.Dialogs.ShowMessage(
                $"About to create {total} entries.\n\n" +
                $"{existingCount} name(s) already exist in your library.\n\nContinue?",
                DialogCaption,
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Warning) == System.Windows.MessageBoxResult.Yes;
        }


        /// <summary>
        /// Asks which Remote Play badge the new entries should get, if any.
        /// </summary>
        /// <summary>
        /// The badge options, built from the one platform list so a new service shows up
        /// everywhere at once.
        /// </summary>
        private static List<Choice> PlatformChoices(
            bool includeNone,
            string noneLabel = "No badge",
            string noneDescription = null)
        {
            var choices = RemotePlayPlatforms.All
                .Select(p => new Choice(RemotePlayPlatforms.DisplayName(p), p))
                .ToList();

            if (includeNone)
            {
                choices.Add(new Choice(noneLabel, RemotePlayPlatform.None, noneDescription));
            }

            return choices;
        }

        private RemotePlayPlatform AskBadgePlatform(int count)
        {
            var subject = count == 1 ? "the new entry" : $"all {count} new entries";

            var chosen = ChoiceWindow.Show(
                PlayniteApi.Dialogs,
                DialogCaption,
                $"Apply a Remote Play cover badge to {subject}?\n\n" +
                "The badge is composited on after metadata supplies a cover.",
                PlatformChoices(includeNone: true),
                cancelText: "No badge");

            return chosen is RemotePlayPlatform platform ? platform : RemotePlayPlatform.None;
        }

        /// <summary>
        /// Asks which badge to apply, offering to keep whatever is already recorded.
        /// Returns null if the user cancelled.
        /// </summary>
        private RemotePlayPlatform? AskBadgePlatform(int count, RemotePlayPlatform recorded)
        {
            var subject = count == 1 ? "this entry" : $"these {count} entries";
            var choices = PlatformChoices(includeNone: false);

            if (recorded != RemotePlayPlatform.None)
            {
                choices.Insert(0, new Choice(
                    $"Keep {RemotePlayPlatforms.DisplayName(recorded)}",
                    recorded,
                    "What these entries are already set to."));
            }

            choices.Add(new Choice("No badge", RemotePlayPlatform.None,
                "Leave covers unbadged. Existing badges stay as they are."));

            var chosen = ChoiceWindow.Show(
                PlayniteApi.Dialogs,
                DialogCaption,
                $"Which cover badge should {subject} get?",
                choices);

            return chosen is RemotePlayPlatform platform ? platform : (RemotePlayPlatform?)null;
        }

        // --------------------------------------------------------------- post-creation chain

        /// <summary>
        /// Runs the automatic follow-up steps over everything a run just created: fill in
        /// metadata, then badge the covers that metadata supplied.
        /// </summary>
        /// <remarks>
        /// Ordering matters and isn't incidental — badging needs a local cover, and the cover
        /// only exists once metadata has been downloaded. Games are re-read from the database
        /// between the two phases so the badge step sees the cover the metadata step just set.
        /// </remarks>
        private PostCreationSummary RunPostCreation(BulkCreateResult result, CopyRules rules, FinishMode mode)
        {
            if (result == null || result.CreatedCount == 0 || mode == FinishMode.Skip)
            {
                return new PostCreationSummary();
            }

            var games = result.CreatedIds
                .Select(id => PlayniteApi.Database.Games.Get(id))
                .Where(g => g != null)
                .ToList();

            if (games.Count == 0)
            {
                return new PostCreationSummary();
            }

            // Badge platforms are per entry, recorded in the ledger as each clone was added.
            // Passing None makes the badge service read each game's own choice, so a batch
            // mixing Xbox and PlayStation rows badges correctly.
            return Finish(games, mode, RemotePlayPlatform.None);
        }

        /// <summary>
        /// Downloads metadata for the given entries, then badges their covers.
        /// </summary>
        /// <remarks>
        /// Shared by the automatic post-creation chain and the manual
        /// <c>Download metadata and badge covers</c> command, so re-running by hand does
        /// exactly what creation would have done. Badging re-reads each game from the database
        /// so it sees the cover the metadata phase just set.
        /// </remarks>
        private PostCreationSummary RunFinishing(
            List<Guid> ids,
            RemotePlayPlatform platform,
            bool wantMetadata,
            bool wantBadges,
            string progressTitle,
            bool refreshAll = false)
        {
            var summary = new PostCreationSummary();
            if (ids == null || ids.Count == 0 || (!wantMetadata && !wantBadges))
            {
                return summary;
            }

            var steps = ids.Count * ((wantMetadata ? 1 : 0) + (wantBadges ? 1 : 0));
            badgeService.FitPolicy = settings.Settings.BadgeFitPolicy;

            var progress = PlayniteApi.Dialogs.ActivateGlobalProgress(
                args =>
                {
                    args.ProgressMaxValue = steps;
                    double done = 0;

                    if (wantMetadata)
                    {
                        var metadataService = new MetadataDownloadService(
                            PlayniteMetadataProviderSource.Discover(PlayniteApi, logger),
                            new PlayniteMetadataGateway(PlayniteApi, logger));

                        foreach (var id in ids)
                        {
                            if (args.CancelToken.IsCancellationRequested)
                            {
                                summary.Canceled = true;
                                return;
                            }

                            var game = PlayniteApi.Database.Games.Get(id);
                            if (game == null)
                            {
                                continue;
                            }

                            args.Text = $"Downloading metadata for {game.Name}...";
                            var outcome = metadataService.Download(
                                game, args.CancelToken, searchName: null, refreshAll: refreshAll);
                            summary.Metadata.Add(outcome);
                            logger.Info(
                                $"Metadata for \"{game.Name}\": {outcome.Status}" +
                                (outcome.FieldsSet.Count > 0
                                    ? $" ({outcome.FieldsSet.Count} fields from {outcome.Source})"
                                    : string.Empty) +
                                (string.IsNullOrEmpty(outcome.Detail) ? string.Empty : $" — {outcome.Detail}"));
                            args.CurrentProgressValue = ++done;
                        }
                    }

                    if (!wantBadges)
                    {
                        return;
                    }

                    foreach (var id in ids)
                    {
                        if (args.CancelToken.IsCancellationRequested)
                        {
                            summary.Canceled = true;
                            return;
                        }

                        // Re-read: the metadata phase above has just changed CoverImage.
                        var game = PlayniteApi.Database.Games.Get(id);
                        if (game == null)
                        {
                            continue;
                        }

                        args.Text = $"Applying badge to {game.Name}...";
                        try
                        {
                            var badged = badgeService.Apply(game, platform, false);
                            summary.Badges.Add(badged);

                            if (badged.Status == BadgeStatus.Badged)
                            {
                                AddBadgeTags(id, badgeLedger.Get(id)?.Platform ?? platform);
                            }
                        }
                        catch (Exception ex)
                        {
                            logger.Error(ex, $"Badging \"{game.Name}\" failed.");
                            summary.Badges.Add(new BadgeOutcome
                            {
                                GameId = id,
                                GameName = game.Name,
                                Status = BadgeStatus.Failed,
                                Detail = ex.Message
                            });
                        }

                        args.CurrentProgressValue = ++done;
                    }
                },
                new GlobalProgressOptions(progressTitle, true)
                {
                    IsIndeterminate = false
                });

            if (progress.Error != null)
            {
                // The games themselves were created fine; only the follow-up broke.
                logger.Error(progress.Error, "Post-creation steps failed.");
                summary.Canceled = true;
            }

            return summary;
        }

        /// <summary>
        /// Runs the full finishing chain — metadata, then badges — over an existing selection.
        /// </summary>
        /// <remarks>
        /// The manual counterpart to what creation does automatically. It exists because the
        /// two steps are order-dependent: badging needs a cover, so if metadata didn't produce
        /// one at creation time (no provider match, a provider outage, or the automatic steps
        /// switched off) the badge step correctly skips, and there has to be a way to pick both
        /// up again afterwards without recreating the entries.
        /// </remarks>
        private void FinishEntries(List<Game> games)
        {
            if (games == null || games.Count == 0)
            {
                return;
            }

            var mode = AskFinishMode(games.Count, includeSkip: true);
            if (mode == null)
            {
                return;
            }

            // Always ask here, unlike the creation path where the dialog already captured a
            // per-row choice. Running this by hand is usually how someone changes their mind,
            // so silently reusing what's on record takes away the one control they came for.
            var recorded = ResolvePlatform(games, askIfUnknown: false);
            var platform = AskBadgePlatform(games.Count, recorded);
            if (platform == null)
            {
                return;
            }

            var summary = Finish(games, mode.Value, platform.Value);

            var message = new StringBuilder();
            message.AppendLine($"Finished {games.Count} selected entr{(games.Count == 1 ? "y" : "ies")}.");
            AppendPostCreation(message, summary);
            PlayniteApi.Dialogs.ShowMessage(message.ToString(), DialogCaption);
        }

        /// <summary>
        /// The finish mode the dialogs start on, honouring the "download metadata
        /// automatically" setting.
        /// </summary>
        private FinishMode DefaultFinishMode()
        {
            return settings.Settings.AutoDownloadMetadata
                ? settings.Settings.DefaultFinishMode
                : FinishMode.Skip;
        }

        /// <summary>
        /// Asks how metadata should be matched. Picking by hand is offered first because it's
        /// the only mode that can't land on the wrong game.
        /// </summary>
        private FinishMode? AskFinishMode(int count, bool includeSkip)
        {
            var choices = new List<Choice>
            {
                new Choice("Pick each match", FinishMode.PickMatches,
                    "Open Playnite's game editor for each entry, where Download Metadata lets " +
                    "you search and choose from a list of results."),
                new Choice("Use entry names", FinishMode.Automatic,
                    "Match automatically on each entry's own name, filling only what's empty."),
                new Choice("Re-download everything", FinishMode.Refresh,
                    "Match on the entry names and replace what's already there — use this to " +
                    "refresh a stale cover or description.")
            };

            if (includeSkip)
            {
                choices.Add(new Choice("Skip metadata", FinishMode.Skip,
                    "Badges and tags only — leave the metadata alone."));
            }

            var chosen = ChoiceWindow.Show(
                PlayniteApi.Dialogs,
                DialogCaption,
                $"Finish {count} entr{(count == 1 ? "y" : "ies")}. How should they be matched?",
                choices);

            return chosen is FinishMode mode ? mode : (FinishMode?)null;
        }

        /// <summary>
        /// The badge platform for a set of entries: whatever they already share, or a fresh
        /// choice when they don't agree.
        /// </summary>
        private RemotePlayPlatform ResolvePlatform(List<Game> games, bool askIfUnknown)
        {
            var recorded = games
                .Select(g => badgeLedger.Get(g.Id)?.Platform ?? RemotePlayPlatform.None)
                .ToList();

            if (recorded.Count > 0 &&
                recorded.All(p => p != RemotePlayPlatform.None) &&
                recorded.Distinct().Count() == 1)
            {
                return recorded[0];
            }

            return askIfUnknown ? AskBadgePlatform(games.Count) : RemotePlayPlatform.None;
        }

        /// <summary>
        /// Downloads metadata in the chosen way, then badges covers.
        /// </summary>
        /// <remarks>
        /// The interactive parts — title prompts, the editor — all run here on the UI thread
        /// before any background work starts, so nothing slow is ever holding the UI while a
        /// dialog is open.
        /// </remarks>
        private PostCreationSummary Finish(List<Game> games, FinishMode mode, RemotePlayPlatform platform)
        {
            var targets = mode == FinishMode.PickMatches
                ? OpenEditorForEach(games)
                : games;

            if (targets.Count == 0)
            {
                return new PostCreationSummary();
            }

            var anyRecorded = targets.Any(
                g => (badgeLedger.Get(g.Id)?.Platform ?? RemotePlayPlatform.None) != RemotePlayPlatform.None);

            return RunFinishing(
                targets.Select(g => g.Id).ToList(),
                platform,
                // The editor path has just done the metadata by hand; re-running it would only
                // fill gaps the user chose to leave.
                wantMetadata: mode == FinishMode.Automatic || mode == FinishMode.Refresh,
                refreshAll: mode == FinishMode.Refresh,
                wantBadges: platform != RemotePlayPlatform.None || anyRecorded,
                progressTitle: $"Finishing {targets.Count} entr{(targets.Count == 1 ? "y" : "ies")}...");
        }

        /// <summary>
        /// Opens Playnite's own game editor for each entry so the user can search metadata and
        /// choose from the results.
        /// </summary>
        /// <remarks>
        /// Metadata plugins expose no candidate search \u2014 a MetadataPlugin only ever hands back
        /// the single match it settled on, so an add-on has nothing to populate a picker with.
        /// The one real result picker is the one inside Playnite's editor, and OpenEditDialog is
        /// the supported way to reach it. Driving a provider's own picker instead (the
        /// interactive request mode) froze the app, which is why this goes through Playnite's
        /// UI rather than around it.
        /// </remarks>
        private List<Game> OpenEditorForEach(List<Game> games)
        {
            var edited = new List<Game>();

            for (var i = 0; i < games.Count; i++)
            {
                var game = games[i];

                if (games.Count > 1)
                {
                    var proceed = PlayniteApi.Dialogs.ShowMessage(
                        $"Opening the editor for \"{game.Name}\" ({i + 1} of {games.Count}).\n\n" +
                        "Use Download Metadata inside it to search and pick the right game, " +
                        "then save.",
                        DialogCaption,
                        System.Windows.MessageBoxButton.OKCancel,
                        System.Windows.MessageBoxImage.Information);

                    if (proceed != System.Windows.MessageBoxResult.OK)
                    {
                        break;
                    }
                }

                try
                {
                    PlayniteApi.MainView.OpenEditDialog(game.Id);
                    edited.Add(game);
                }
                catch (Exception ex)
                {
                    logger.Error(ex, $"Could not open the editor for \"{game.Name}\".");
                }
            }

            return edited;
        }


        // ------------------------------------------------------------------- cover badges

        /// <summary>
        /// Changes which Remote Play badge entries carry, or takes the badge off entirely.
        /// </summary>
        /// <remarks>
        /// Always composites from the preserved unbadged original rather than the current
        /// cover, so switching Xbox to PlayStation replaces the badge instead of stacking a
        /// second one on top. Removing puts the original cover back.
        /// </remarks>
        private void SwitchBadge(List<Game> games)
        {
            if (games == null || games.Count == 0)
            {
                return;
            }

            var chosen = ChoiceWindow.Show(
                PlayniteApi.Dialogs,
                DialogCaption,
                $"Which badge should {(games.Count == 1 ? "this entry" : $"these {games.Count} entries")} carry?",
                PlatformChoices(includeNone: true, noneLabel: "Remove the badge",
                    noneDescription: "Restore the original unbadged cover."));

            if (chosen == null)
            {
                return;
            }

            var target = (RemotePlayPlatform)chosen;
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

                        var game = PlayniteApi.Database.Games.Get(games[i].Id) ?? games[i];
                        args.Text = target == RemotePlayPlatform.None
                            ? $"Removing badge from {game.Name}..."
                            : $"Switching {game.Name} to {RemotePlayPlatforms.DisplayName(target)}...";

                        try
                        {
                            if (target == RemotePlayPlatform.None)
                            {
                                outcomes.Add(badgeService.Remove(game));
                            }
                            else
                            {
                                badgeLedger.SetPlatform(game.Id, target);
                                var badged = badgeService.Apply(game, target, regenerate: true);
                                outcomes.Add(badged);

                                if (badged.Status == BadgeStatus.Badged)
                                {
                                    AddBadgeTags(game.Id, target);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            logger.Error(ex, $"Switching the badge on \"{game.Name}\" failed.");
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
                new GlobalProgressOptions($"Updating {games.Count} badge(s)...", true)
                {
                    IsIndeterminate = false
                });

            if (progress.Error != null)
            {
                logger.Error(progress.Error, "Badge switch failed.");
                PlayniteApi.Dialogs.ShowErrorMessage(
                    "Switching badges failed:\n\n" + progress.Error.Message, DialogCaption);
                return;
            }

            var changed = outcomes.Count(o => o.Status == BadgeStatus.Badged);
            var message = new StringBuilder();
            message.AppendLine(target == RemotePlayPlatform.None
                ? $"Removed the badge from {changed} of {outcomes.Count} entr{(outcomes.Count == 1 ? "y" : "ies")}."
                : $"Switched {changed} of {outcomes.Count} entr{(outcomes.Count == 1 ? "y" : "ies")} " +
                  $"to {RemotePlayPlatforms.DisplayName(target)}.");

            foreach (var group in outcomes.Where(o => o.Status != BadgeStatus.Badged).GroupBy(o => o.Status))
            {
                message.AppendLine();
                message.AppendLine($"{DescribeSkip(group.Key)}: {group.Count()}");
                foreach (var item in group.Take(4))
                {
                    message.AppendLine($"  {item.GameName} \u2014 {item.Detail}");
                }
            }

            if (outcomes.Any(o => o.Status == BadgeStatus.Failed &&
                                  (o.Detail ?? string.Empty).Contains("no longer available")))
            {
                message.AppendLine();
                message.Append(
                    "Entries badged before the original cover was preserved can't be switched. " +
                    "Clear the cover and re-run Download metadata and badge covers.");
            }

            PlayniteApi.Dialogs.ShowMessage(message.ToString(), DialogCaption);
        }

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
                            var badged = badgeService.Apply(game, fallback, regenerate);
                            outcomes.Add(badged);

                            if (badged.Status == BadgeStatus.Badged)
                            {
                                AddBadgeTags(game.Id, badgeLedger.Get(game.Id)?.Platform ?? fallback);
                            }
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
                new GlobalProgressOptions($"Applying cover badges to {games.Count} game(s)...", true)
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

            var subject = unrecordedCount == totalCount
                ? $"{totalCount} selected entr{(totalCount == 1 ? "y has" : "ies have")}"
                : $"{unrecordedCount} of {totalCount} selected entries have";

            var chosen = ChoiceWindow.Show(
                PlayniteApi.Dialogs,
                DialogCaption,
                $"{subject} no Remote Play platform recorded.\n\nWhich badge should they get?",
                PlatformChoices(includeNone: false));

            if (chosen is RemotePlayPlatform picked)
            {
                platform = picked;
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
            List<KeyValuePair<Game, DuplicateEntry>> work,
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
                    var entry = work[i].Value;
                    var name = entry.Name;

                    try
                    {
                        var clone = cloneService.CreateClone(template, name, RulesFor(rules, entry));
                        PlayniteApi.Database.Games.Add(clone);
                        result.CreatedIds.Add(clone.Id);
                        result.CreatedNames.Add(clone.Name);

                        // Remember the platform now; the badge can only be applied later,
                        // once a metadata download has given the entry a cover.
                        if (entry.Platform != RemotePlayPlatform.None)
                        {
                            badgeLedger.SetPlatform(clone.Id, entry.Platform);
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

        /// <summary>
        /// The copy rules for one entry, with its Remote Play tags folded in.
        /// </summary>
        /// <remarks>
        /// Tagging is driven by the entry's badge platform rather than applied blanket, so a
        /// plain duplicate run never acquires a cloud-gaming tag it has no business having.
        /// </remarks>
        /// <summary>
        /// The copy rules for one entry, with its Remote Play tags folded in.
        /// </summary>
        /// <remarks>
        /// Driven by the entry's own badge, not applied across the run. A row with no badge is
        /// just a duplicate and has no business carrying a cloud-gaming tag, while a badged one
        /// gets tagged without anyone having to remember to type it. Whatever was typed into
        /// the dialog's tag box applies to every row either way.
        /// </remarks>
        private CopyRules RulesFor(CopyRules rules, DuplicateEntry entry)
        {
            if (entry.Platform == RemotePlayPlatform.None)
            {
                return rules;
            }

            var tags = new List<string>();
            if (!string.IsNullOrWhiteSpace(settings.Settings.RemotePlayTag))
            {
                tags.AddRange(CopyRules.ParseTags(settings.Settings.RemotePlayTag));
            }

            if (settings.Settings.TagWithPlatformName)
            {
                tags.Add($"{RemotePlayPlatforms.DisplayName(entry.Platform)} Remote Play");
            }

            var missing = tags
                .Where(t => !rules.AddTags.Contains(t, StringComparer.OrdinalIgnoreCase))
                .ToList();

            if (missing.Count == 0)
            {
                return rules;
            }

            var entryRules = rules.Clone();
            entryRules.AddTags.AddRange(missing);
            return entryRules;
        }

        /// <summary>
        /// Ensures a badged entry carries its Remote Play tags.
        /// </summary>
        /// <remarks>
        /// Additive: existing tags are kept, and the entry is only written if something is
        /// genuinely missing. Runs after badging rather than during creation, so entries badged
        /// later — or switched between services — pick the tags up too, instead of only the
        /// ones that happened to be tagged when they were made.
        ///
        /// Writes to a copy, never the instance the database handed out. See sdk-notes.
        /// </remarks>
        private void AddBadgeTags(Guid gameId, RemotePlayPlatform platform)
        {
            if (platform == RemotePlayPlatform.None)
            {
                return;
            }

            var names = CopyRules.ParseTags(settings.Settings.RemotePlayTag);
            if (settings.Settings.TagWithPlatformName)
            {
                names.Add($"{RemotePlayPlatforms.DisplayName(platform)} Remote Play");
            }

            if (names.Count == 0)
            {
                return;
            }

            try
            {
                var game = PlayniteApi.Database.Games.Get(gameId);
                if (game == null)
                {
                    return;
                }

                var existing = game.TagIds ?? new List<Guid>();
                var missing = names
                    .Select(n => references.EnsureTag(n))
                    .Where(id => id != Guid.Empty && !existing.Contains(id))
                    .Distinct()
                    .ToList();

                if (missing.Count == 0)
                {
                    return;
                }

                var update = game.GetCopy();
                update.TagIds = new List<Guid>(existing);
                update.TagIds.AddRange(missing);
                PlayniteApi.Database.Games.Update(update);
            }
            catch (Exception ex)
            {
                // A missing tag shouldn't cost the badge that was just applied successfully.
                logger.Error(ex, $"Could not tag game {gameId}.");
            }
        }

        // ------------------------------------------------------------------------ results

        private void ReportResult(BulkCreateResult result, PostCreationSummary post = null)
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

            AppendPostCreation(message, post);

            const string undo = "Undo";
            var choice = MessageWindow.Show(
                PlayniteApi.Dialogs, DialogCaption, message.ToString(), undo, "Close");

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

        /// <summary>
        /// Summarises the automatic metadata and badge steps, and tells the user what to do
        /// next when they didn't run or didn't fully succeed.
        /// </summary>
        private static void AppendPostCreation(StringBuilder message, PostCreationSummary post)
        {
            if (post == null || !post.RanAnything)
            {
                message.AppendLine();
                message.Append("Next: run Library > Download metadata... on the selected entries.");
                return;
            }

            if (post.Metadata.Count > 0)
            {
                message.AppendLine();
                var updated = post.Metadata.Count(m => m.Status == MetadataStatus.Updated);
                message.AppendLine($"Metadata: filled in {updated} of {post.Metadata.Count}.");

                if (post.Metadata.Any(m => m.Status == MetadataStatus.NoProviders))
                {
                    message.AppendLine("  No metadata extensions are installed — install one, e.g. IGDB.");
                }
                else
                {
                    var nothing = post.Metadata.Count(m => m.Status == MetadataStatus.NothingFound);
                    if (nothing > 0)
                    {
                        message.AppendLine($"  {nothing} had no match — check the names and retry.");
                    }

                    var failed = post.Metadata.Count(m => m.Status == MetadataStatus.Failed);
                    if (failed > 0)
                    {
                        message.AppendLine($"  {failed} failed (see playnite.log).");
                    }
                }
            }

            if (post.Badges.Count > 0)
            {
                message.AppendLine();
                var badged = post.Badges.Count(b => b.Status == BadgeStatus.Badged);
                message.AppendLine($"Badges: applied to {badged} of {post.Badges.Count}.");

                foreach (var group in post.Badges
                             .Where(b => b.Status != BadgeStatus.Badged)
                             .GroupBy(b => b.Status))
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

                if (badged < post.Badges.Count)
                {
                    message.AppendLine(
                        "  Re-run \"Apply cover badges\" once the missing covers exist.");
                }
            }

            if (post.Canceled)
            {
                message.AppendLine();
                message.Append("Finishing steps were cancelled — the created games are unaffected.");
            }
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
