using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using UtilitySuite.Services;

namespace UtilitySuite.Remote;

// The two jobs that only Windows itself may do on a PC that's being looked after: repairing Windows, and switching a
// start-up app that's shared by everyone on or off. Nobody is there to answer Windows' permission question, so the user
// agrees once, when they switch the helper on. That sets up a task (see HelperSetup) which runs ServeAsync.
//
// Any program this user runs could ask for these jobs too, so they're all it can do, and it checks everything itself.
public static class AdministratorJobs
{
    public const string Command = "--administrator-jobs";
    public const string TaskName = "Utility Suite helper jobs";

    public const string Repair = "repair";
    public const string SetStartUp = "set-start-up";

    private const string PipeName = "UtilitySuite.AdministratorJobs";
    private const int LargestMessage = 16 * 1024;

    private static readonly TimeSpan IdleLimit = TimeSpan.FromSeconds(30);

    // What the jobs do. Only the tests use anything else.
    public sealed record Work(Func<IProgress<string>, Task<bool>> Repair, Func<string[], bool> SetStartUp)
    {
        public static Work Real { get; } = new(WindowsRepair.RunAsync, StartUpService.ApplyAsAdministrator);
    }

    // The helper's side: starts the task and asks it to do a job.
    public static async Task<PermissionResult> RunAsync(string job, string[]? arguments = null, IProgress<string>? progress = null)
    {
        // The task closes when it has nothing to do. If that happens just as we ask, it needs starting again.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (!StartTask()) return PermissionResult.Refused;

            try
            {
                return await AskAsync(PipeName, job, arguments, progress, TimeSpan.FromSeconds(20));
            }
            catch (TimeoutException)
            {
                // Not there. Try once more.
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return PermissionResult.Failed;
            }
        }

        return PermissionResult.Failed;
    }

    public static async Task<PermissionResult> AskAsync(string pipeName, string job, string[]? arguments, IProgress<string>? progress, TimeSpan patience)
    {
        await using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        await pipe.ConnectAsync(patience, CancellationToken.None);

        using var messages = new MessageStream(pipe);
        await messages.SendAsync(Message.With(1, job, arguments ?? []));

        while (await messages.ReceiveAsync(LargestMessage) is { } message)
        {
            if (message.Kind != Answers.Progress) return message.Kind == Answers.Done ? PermissionResult.Done : PermissionResult.Failed;
            progress?.Report(message.Read<string>());
        }

        return PermissionResult.Failed;
    }

    // The task's side. Runs as Windows itself, for the one user who agreed to it, until it has had nothing to do for a while.
    public static async Task ServeAsync(SecurityIdentifier user, string pipeName = PipeName, Work? work = null, TimeSpan? idleLimit = null)
    {
        work ??= Work.Real;
        var running = new List<Task>();
        var isFirst = true;

        while (true)
        {
            var pipe = Open(user, pipeName, isFirst);
            isFirst = false;

            using var limit = new CancellationTokenSource(idleLimit ?? IdleLimit);
            try
            {
                await pipe.WaitForConnectionAsync(limit.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException)
            {
                await pipe.DisposeAsync();
                running.RemoveAll(job => job.IsCompleted);
                if (running.Count == 0 && ex is OperationCanceledException) return;
                continue;
            }

            running.Add(HandleAsync(pipe, work));
        }
    }

    // Whether the user has agreed to these jobs on this PC.
    public static bool IsSetUp => FindTask() != null;

    private static bool StartTask()
    {
        try
        {
            if (FindTask() is not { } task) return false;
            task.Run(null); // does nothing if it's already running
            return true;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static dynamic? FindTask()
    {
        try
        {
            dynamic tasks = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!)!;
            tasks.Connect();
            return tasks.GetFolder(@"\").GetTask(TaskName);
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException)
        {
            return null; // not there, or it belongs to another user of this PC
        }
    }

    private static NamedPipeServerStream Open(SecurityIdentifier user, string name, bool isFirst)
    {
        var rules = new PipeSecurity();

        // Only from this PC, and only by the user who agreed.
        rules.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        rules.AddAccessRule(new PipeAccessRule(user, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        using (var me = WindowsIdentity.GetCurrent())
        {
            rules.AddAccessRule(new PipeAccessRule(me.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        }

        // "First" makes this fail if another program has already taken the name to listen in.
        var options = PipeOptions.Asynchronous | (isFirst ? PipeOptions.FirstPipeInstance : 0);
        return NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte, options, 4096, 4096, rules);
    }

    private static async Task HandleAsync(NamedPipeServerStream pipe, Work work)
    {
        using var messages = new MessageStream(pipe);
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            if (await messages.ReceiveAsync(LargestMessage, limit.Token) is not { } request) return;

            bool done;
            try
            {
                done = request.Kind switch
                {
                    Repair => await work.Repair(new Steps(messages)),
                    SetStartUp => await Task.Run(() => work.SetStartUp(request.Read<string[]>())),
                    _ => false
                };
            }
            catch
            {
                done = false;
            }

            await messages.SendAsync(new Message(request.Id, done ? Answers.Done : Answers.Failed));
        }
        catch
        {
            // Whoever asked has gone.
        }
    }

    private sealed class Steps(MessageStream messages) : IProgress<string>
    {
        public void Report(string step) => _ = SendAsync(step);

        private async Task SendAsync(string step)
        {
            try { await messages.SendAsync(Message.With(1, Answers.Progress, step)); }
            catch { /* whoever asked has gone; the repair carries on */ }
        }
    }
}
