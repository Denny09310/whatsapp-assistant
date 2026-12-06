using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;

using Microsoft.Extensions.AI;

namespace Assistant.Api.Services;

internal static partial class TaskReminderToolFactory
{
    [GeneratedRegex(
        """^\s*(?:(?:hey|please|okay|ok|hi)[,\s!]+)*(?:(?:can|could|would)\s+you\s+)?(?:please\s+)?(?:(?:remind|reminf)\s+me|(?:set|create|schedule)\s+(?:a\s+)?reminder|remember\s+to|don't\s+let\s+me\s+forget|dont\s+let\s+me\s+forget|ping\s+me|notify\s+me)\b""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ExplicitReminderRequest { get; }

    public static AIFunction[] Create(
        string chatId,
        string currentUserMessage,
        TaskReminderService service)
    {
        var currentMessageRequestsReminder =
            ExplicitReminderRequest.IsMatch(currentUserMessage);
        var tools = new ChatTaskReminderTools(
            chatId,
            currentMessageRequestsReminder,
            service);
        var functions = new List<AIFunction>
        {
            AIFunctionFactory.Create(
                tools.AddTaskAsync,
                "add_task",
                "Add a task to this WhatsApp chat's task list."),
            AIFunctionFactory.Create(
                tools.ListTasksAsync,
                "list_tasks",
                "List tasks belonging to this WhatsApp chat."),
            AIFunctionFactory.Create(
                tools.CompleteTaskAsync,
                "complete_task",
                "Mark one of this chat's tasks as complete using its task ID."),
            AIFunctionFactory.Create(
                tools.DeleteTaskAsync,
                "delete_task",
                "Delete one of this chat's tasks using its task ID.")
        };

        if (currentMessageRequestsReminder)
        {
            functions.Add(AIFunctionFactory.Create(
                tools.CreateReminderAsync,
                "create_reminder",
                "Schedule a one-time reminder for a specific local date and time in this chat. Use create_reminder_in instead when the user gives a relative delay such as 'in 5 minutes'."));
            functions.Add(AIFunctionFactory.Create(
                tools.CreateReminderInAsync,
                "create_reminder_in",
                "Schedule a one-time reminder after a relative number of minutes from now. Use this for requests such as 'in 1 minute' or 'in 5 minutes'; pass the number of minutes directly without calculating a clock time."));
        }

        functions.Add(AIFunctionFactory.Create(
            tools.ListRemindersAsync,
            "list_reminders",
            "List upcoming reminders belonging to this WhatsApp chat."));
        functions.Add(AIFunctionFactory.Create(
            tools.CancelReminderAsync,
            "cancel_reminder",
            "Cancel one of this chat's reminders using its reminder ID."));

        return [.. functions];
    }

    private sealed class ChatTaskReminderTools(
        string chatId,
        bool currentMessageRequestsReminder,
        TaskReminderService service)
    {
        [Description("The task title. Keep it concise and preserve the user's wording.")]
        public async Task<string> AddTaskAsync(
            string title,
            CancellationToken cancellationToken)
        {
            try
            {
                var task = await service.AddTaskAsync(chatId, title, cancellationToken);
                return $"Added task [{task.Id:N}]: {task.Title}";
            }
            catch (ArgumentException exception)
            {
                return exception.Message;
            }
        }

        [Description("Whether completed tasks should also be included.")]
        public async Task<string> ListTasksAsync(
            bool includeCompleted,
            CancellationToken cancellationToken)
        {
            var tasks = await service.ListTasksAsync(chatId, includeCompleted, cancellationToken);
            return tasks.Count == 0
                ? "There are no matching tasks."
                : string.Join(
                    Environment.NewLine,
                    tasks.Select(task =>
                        $"- [{task.Id:N}] {task.Title}"
                        + (task.CompletedAtUtc is null ? string.Empty : " (completed)")));
        }

        [Description("The task ID returned by add_task or list_tasks.")]
        public async Task<string> CompleteTaskAsync(
            string taskId,
            CancellationToken cancellationToken)
            => await service.CompleteTaskAsync(chatId, taskId, cancellationToken)
                ? "Task marked complete."
                : "No task with that ID exists in this chat.";

        [Description("The task ID returned by add_task or list_tasks.")]
        public async Task<string> DeleteTaskAsync(
            string taskId,
            CancellationToken cancellationToken)
            => await service.DeleteTaskAsync(chatId, taskId, cancellationToken)
                ? "Task deleted."
                : "No task with that ID exists in this chat.";

        [Description("The reminder text, for example 'take the evening medicine'.")]
        public async Task<string> CreateReminderAsync(
            string text,
            [Description("The local date and time in YYYY-MM-DDTHH:mm format. Ask the user to clarify any missing or ambiguous date/time rather than guessing.")]
            string localDateTime,
            CancellationToken cancellationToken)
        {
            if (!currentMessageRequestsReminder)
            {
                return "No reminder was scheduled. The latest user message is not an explicit reminder request.";
            }

            try
            {
                var reminder = await service.CreateReminderAsync(
                    chatId,
                    text,
                    localDateTime,
                    cancellationToken);
                return $"Reminder [{reminder.Id:N}] scheduled for "
                    + reminder.DueAtUtc.ToString("u", CultureInfo.InvariantCulture)
                    + " UTC.";
            }
            catch (ArgumentException exception)
            {
                return exception.Message;
            }
        }

        [Description("The reminder text, for example 'drink water'.")]
        public async Task<string> CreateReminderInAsync(
            string text,
            [Description("The exact positive number of minutes from now requested by the user. For example, for 'in 5 minutes' pass 5; do not convert it to a clock time.")]
            int minutesFromNow,
            CancellationToken cancellationToken)
        {
            if (!currentMessageRequestsReminder)
            {
                return "No reminder was scheduled. The latest user message is not an explicit reminder request.";
            }

            try
            {
                var reminder = await service.CreateReminderInAsync(
                    chatId,
                    text,
                    minutesFromNow,
                    cancellationToken);
                return $"Reminder [{reminder.Id:N}] scheduled in {minutesFromNow} minute(s).";
            }
            catch (ArgumentException exception)
            {
                return exception.Message;
            }
        }

        public async Task<string> ListRemindersAsync(CancellationToken cancellationToken)
        {
            var reminders = await service.ListRemindersAsync(chatId, cancellationToken);
            return reminders.Count == 0
                ? "There are no upcoming reminders."
                : string.Join(
                    Environment.NewLine,
                    reminders.Select(reminder =>
                        $"- [{reminder.Id:N}] {reminder.Text} at "
                        + reminder.DueAtUtc.ToString("u", CultureInfo.InvariantCulture)
                        + " UTC"));
        }

        [Description("The reminder ID returned by create_reminder or list_reminders.")]
        public async Task<string> CancelReminderAsync(
            string reminderId,
            CancellationToken cancellationToken)
            => await service.CancelReminderAsync(chatId, reminderId, cancellationToken)
                ? "Reminder cancelled."
                : "No reminder with that ID exists in this chat.";
    }
}
