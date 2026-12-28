namespace Watchious.Doctor.AppIntents;

/// <summary>
/// The intents for the Action button of an Apple Watch Ultra: https://developer.apple.com/documentation/appintents/actionbuttonarticle. The watch
/// lists the workouts that the app starts in Settings &gt; Action Button.
/// </summary>
internal static class ActionButtonFiles
{
    public const string StartWorkout = "StartWorkout";
    public const string PauseWorkout = "PauseWorkout";
    public const string ResumeWorkout = "ResumeWorkout";

    /// <summary>What an intent is for the watch. All that start a workout are together in one type more, as Apple wants it.</summary>
    public static string ProtocolOf(AppIntentItem intent)
    {
        return intent.ActionButton is PauseWorkout or ResumeWorkout ? $"{intent.ActionButton}Intent" : "AppIntent";
    }

    /// <summary>Nothing for an app without a workout for the button.</summary>
    public static string Create(IReadOnlyList<AppIntentItem> intents)
    {
        var workouts = intents.Where(intent => intent.ActionButton == StartWorkout).ToList();
        if (workouts.Count == 0)
        {
            return string.Empty;
        }

        // Apple wants names for the type and for its parameter too. The user reads those of the workouts.
        var title = AppIntentsFiles.TextOf(workouts[0], "title", workouts[0].Title!);
        return $$"""
            enum WatchiousWorkoutStyle: String, AppEnum {
            {{string.Join('\n', workouts.Select(workout => $"    case {CaseOf(workout)} = \"{workout.Id}\""))}}

                static let typeDisplayRepresentation = TypeDisplayRepresentation(name: {{title}})
                static let caseDisplayRepresentations: [WatchiousWorkoutStyle: DisplayRepresentation] = [
            {{string.Join('\n', workouts.Select(workout => $"        .{CaseOf(workout)}: DisplayRepresentation({CreateTexts(workout)}),"))}}
                ]
            }

            struct WatchiousStartWorkout: StartWorkoutIntent {
                static let title = {{title}}
                static let supportedModes: IntentModes = .foreground(.immediate)
                static let allowedExecutionTargets: IntentExecutionTargets = .main
                static var suggestedWorkouts: [WatchiousStartWorkout] {
                    [{{string.Join(", ", workouts.Select(workout => $"WatchiousStartWorkout(style: .{CaseOf(workout)})"))}}]
                }

                @Parameter(title: {{title}})
                var workoutStyle: WatchiousWorkoutStyle

                init() {
                    workoutStyle = .{{CaseOf(workouts[0])}}
                }

                var displayRepresentation: DisplayRepresentation {
                    WatchiousWorkoutStyle.caseDisplayRepresentations[workoutStyle]!
                }

                // Without words, unlike from Siri: the button has opened the app.
                func perform() async throws -> some IntentResult {
                    _ = try await performWatchiousAppIntent(workoutStyle.rawValue)
                    return .result()
                }
            }

            extension WatchiousActionButton: WatchiousActionButtonSource {
                static func setNextAction(_ id: String) async throws {
                    switch id {
            {{string.Join('\n', intents.Select(intent =>
                $"        case \"{intent.Id}\": try await WatchiousStartWorkout().donate(result: .result(actionButtonIntent: {AppIntentsFiles.TypeNameOf(intent.Id)}()))"))}}
                    default: break
                    }
                }
            }

            """;
    }

    // An id can be a word of Swift, such as repeat.
    private static string CaseOf(AppIntentItem workout)
    {
        return $"workout_{workout.Id}";
    }

    private static string CreateTexts(AppIntentItem workout)
    {
        var title = $"title: {AppIntentsFiles.TextOf(workout, "title", workout.Title!)}";
        return workout.Description is null ? title : $"{title}, subtitle: {AppIntentsFiles.TextOf(workout, "description", workout.Description)}";
    }
}
