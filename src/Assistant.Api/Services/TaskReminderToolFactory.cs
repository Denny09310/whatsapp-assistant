using System.ComponentModel;
using System.Globalization;

using Microsoft.Extensions.AI;

namespace Assistant.Api.Services;

internal static class TaskReminderToolFactory
{
    public static AIFunction[] Create(string chatId, TaskReminderService service)
    {
        var tools = new ChatTaskReminderTools(chatId, service);
        return
        [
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
                "Delete one of this chat's tasks using its task ID."),
            AIFunctionFactory.Create(
                tools.CreateReminderAsync,
                "create_reminder",
                "Schedule a one-time reminder in this chat using its local time zone."),
            AIFunctionFactory.Create(
                tools.ListRemindersAsync,
                "list_reminders",
                "List upcoming reminders belonging to this WhatsApp chat."),
            AIFunctionFactory.Create(
                tools.CancelReminderAsync,
                "cancel_reminder",
                "Cancel one of this chat's reminders using its reminder ID.")
        ];
    }

    private sealed class ChatTaskReminderTools(string chatId, TaskReminderService service)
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
