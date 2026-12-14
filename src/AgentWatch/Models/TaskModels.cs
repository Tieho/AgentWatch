namespace AgentWatch.Models;

public enum AgentSource { Claude, Codex }

public enum AgentTaskStatus { Running, Completed, Failed, Stopped, Lost }

/// <summary>Mutable task state owned by a source (background thread only).</summary>
public sealed class TaskRecord
{
    public required string Key { get; init; }
    public AgentSource Source { get; init; }
    public string SessionKey { get; set; } = "";
    public string SessionName { get; set; } = "";
    public string Project { get; set; } = "";
    public string Description { get; set; } = "";
    public string Command { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    /// <summary>
    /// The earliest its process can have started, when that is before <see cref="StartedAt"/>: Claude Code starts a
    /// shell while the tool call is still streaming, and only writes the call to the transcript once it is complete.
    /// </summary>
    public DateTimeOffset? SpawnAfter { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    public AgentTaskStatus Status { get; set; } = AgentTaskStatus.Running;
    public bool IsBackground { get; set; }
    public string? BackgroundId { get; set; }
    public string? OutputFile { get; set; }
    public int? ExitCode { get; set; }
    public string? StatusDetail { get; set; }
    /// <summary>Assistant message id (Claude) used to detect orphaned foreground calls.</summary>
    public string? MessageId { get; set; }

    /// <summary>Ended only because its process went away; a result recorded later still replaces it.</summary>
    public bool ProvisionalEnd { get; private set; }

    public void Finish(AgentTaskStatus status, DateTimeOffset at, string? detail = null)
    {
        if (Status != AgentTaskStatus.Running && !ProvisionalEnd) return;
        if (ProvisionalEnd) StatusDetail = null;
        ProvisionalEnd = false;
        Status = status;
        EndedAt = at < StartedAt ? StartedAt : at;
        if (detail != null) StatusDetail = detail;
    }

    /// <summary>The command's shell has exited but no result was recorded (e.g. the agent's turn was stopped).</summary>
    public void FinishProvisionally(DateTimeOffset at, string detail)
    {
        if (Status != AgentTaskStatus.Running) return;
        Finish(AgentTaskStatus.Lost, at, detail);
        ProvisionalEnd = true;
    }

    public TaskSnapshot ToSnapshot() => new(Key, Source, SessionName, Project, Description, Command,
        StartedAt, EndedAt, Status, IsBackground, OutputFile, ExitCode, StatusDetail, SessionKey, SpawnAfter);
}

public sealed record TaskSnapshot(
    string Key,
    AgentSource Source,
    string SessionName,
    string Project,
    string Description,
    string Command,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    AgentTaskStatus Status,
    bool IsBackground,
    string? OutputFile,
    int? ExitCode,
    string? StatusDetail,
    string SessionKey = "",
    DateTimeOffset? SpawnAfter = null)
{
    public TimeSpan Duration => (EndedAt ?? DateTimeOffset.Now) - StartedAt;
}

public sealed record SessionSnapshot(
    string Key,
    AgentSource Source,
    string Name,
    string Project,
    bool Busy,
    DateTimeOffset Since,
    int RunningTasks = 0,
    DateTimeOffset? OldestTaskStart = null,
    SessionActivity? Activity = null,
    string? WaitingFor = null,
    DateTimeOffset? WaitingSince = null,
    int? Pid = null);

public sealed record ActivityStep(DateTimeOffset At, string Text);

/// <summary>What a session's agent is doing in its current turn.</summary>
public sealed record SessionActivity(
    string Now,
    DateTimeOffset NowSince,
    DateTimeOffset? TurnStart,
    int TurnSteps,
    IReadOnlyList<ActivityStep> Steps);

/// <summary>Child programs of one kind (same name and window title) under a running program.</summary>
public sealed record ChildGroup(string Name, string? Title, int Count, double? Cpu, bool NotResponding = false);

/// <summary>A program a task is running, with its window title and its child programs.</summary>
public sealed record RunningProcess(int Pid, string Name, string Args, string CommandLine, DateTimeOffset Started, string Chain,
    bool IsShell, double? Cpu, string Tag, string FriendlyName, string? Title, IReadOnlyList<ChildGroup> Children,
    bool NotResponding = false)
{
    /// <summary>Not under the task's shell: DETACHED (its launcher exited) or RELATED (already running, used by the command).</summary>
    public bool Outside => Tag.Length > 0;
}

/// <summary>
/// What a running task is executing right now: the programs under its shell, and programs it detached.
/// While the shell has no child, LastRan says what it ran last and LastEnded when that went away.
/// </summary>
public sealed record ProcessDetail(int ShellPid, IReadOnlyList<RunningProcess> Procs, string? LastRan, DateTimeOffset? LastEnded);

public sealed record OutputInfo(string? LastLine, double? Percent);

public sealed record Estimate(double Seconds, int Samples);

public sealed record MonitorSnapshot(
    IReadOnlyList<TaskSnapshot> Tasks,
    IReadOnlyList<SessionSnapshot> Sessions,
    IReadOnlyDictionary<string, OutputInfo> Outputs,
    IReadOnlyDictionary<string, Estimate> Estimates,
    IReadOnlyDictionary<string, ProcessDetail> Processes);
