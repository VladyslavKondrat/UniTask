using System.Text.RegularExpressions;

namespace UniTask.Plans.Lab5.Tests;

public sealed class RestAndErrorCatalogTests
{
    private const string CatalogRelativePath = "docs/architecture/rest-and-error-catalog.md";

    [Fact]
    public void Check_EndpointCatalog_RequiredColumnsContextsAndSuccessCodes_ShouldBePresent()
    {
        var catalog = ReadCatalog();
        var (headers, rows) = ReadEndpointTable(catalog);

        Assert.Equal(
            new[]
            {
                "Microservice",
                "HTTP Method & URI Path (/api/v1/...)",
                "CQRS Command / Query",
                "Initial State -> Target State",
                "Success Code",
                "Safe?",
                "Idempotent?"
            },
            headers);
        Assert.True(rows.Count >= 6, $"Expected at least 6 endpoint rows, found {rows.Count}.");
        Assert.Contains(rows, row => row[0].Contains("ApplicationFulfillment", StringComparison.Ordinal));
        Assert.Contains(rows, row => row[0].Contains("TaskManagement", StringComparison.Ordinal));

        foreach (var endpoint in new[]
        {
            "POST /api/v1/applications",
            "POST /api/v1/applications/{id}/tasks",
            "DELETE /api/v1/applications/{id}/tasks/{taskId}",
            "POST /api/v1/applications/{id}/submission",
            "POST /api/v1/applications/{id}/assignment",
            "POST /api/v1/applications/{id}/escrow-holds",
            "POST /api/v1/applications/{id}/completion",
            "POST /api/v1/applications/{id}/cancellation",
            "GET /api/v1/applications",
            "GET /api/v1/applications/{id}",
            "POST /api/v1/tasks",
            "POST /api/v1/tasks/{id}/publication",
            "POST /api/v1/tasks/{id}/assignments",
            "GET /api/v1/tasks"
        })
        {
            Assert.Contains(
                rows,
                row => row[1].Contains(endpoint, StringComparison.Ordinal));
        }

        var successCodes = rows
            .SelectMany(row => Regex.Matches(row[4], @"\b2\d\d\b").Select(match => match.Value))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("200", successCodes);
        Assert.Contains("201", successCodes);
        Assert.Contains("202", successCodes);
        Assert.Contains("204", successCodes);
        Assert.Contains("Location", catalog, StringComparison.Ordinal);
    }

    [Fact]
    public void Check_EndpointCatalog_BusinessIntentAndLegacyCompatibility_ShouldBeDocumented()
    {
        var catalog = ReadCatalog();
        var (_, rows) = ReadEndpointTable(catalog);

        Assert.DoesNotContain(
            rows,
            row => row[1].Contains("PUT /api/v1/applications/{id}", StringComparison.Ordinal)
                || row[1].Contains("PUT /api/v1/tasks/{id}", StringComparison.Ordinal));
        Assert.Contains("RMM Level 2", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RMM Level 3", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("_links", catalog, StringComparison.Ordinal);
        Assert.Contains("/api/tasks/{id}/publish", catalog, StringComparison.Ordinal);
        Assert.Contains("deprecated", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Deprecation", catalog, StringComparison.Ordinal);
        Assert.Contains("Sunset", catalog, StringComparison.Ordinal);
        Assert.Contains("stateDiagram", catalog, StringComparison.Ordinal);
        Assert.Contains("raw JSON array", catalog, StringComparison.OrdinalIgnoreCase);

        foreach (var state in new[] { "Draft", "Open", "InProgress", "Completed", "Cancelled" })
        {
            Assert.Contains(state, catalog, StringComparison.Ordinal);
        }

        Assert.Contains("409", catalog, StringComparison.Ordinal);
        Assert.Contains("422", catalog, StringComparison.Ordinal);
    }

    [Fact]
    public void Check_Task1AcceptanceCriteria_StateMachineEndpointsAndCollectionPagination_ShouldBeSatisfied()
    {
        var catalog = ReadCatalog();
        var (_, rows) = ReadEndpointTable(catalog);
        var transitionRows = rows
            .Where(row => row[3].Contains("->", StringComparison.Ordinal)
                && !row[3].Contains("read-only", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var intentionSubresources = transitionRows
            .Where(row => row[1].StartsWith("POST ", StringComparison.Ordinal)
                || row[1].StartsWith("DELETE ", StringComparison.Ordinal))
            .Where(row => row[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]
                .Split('/', StringSplitOptions.RemoveEmptyEntries).Length >= 5)
            .ToArray();
        var collection = Assert.Single(
            rows,
            row => row[1].Equals("GET /api/v1/applications", StringComparison.Ordinal));

        Assert.True(
            transitionRows.Length >= 6,
            $"Expected at least 6 endpoints mapped to state transitions, found {transitionRows.Length}.");
        Assert.True(
            intentionSubresources.Length >= 6,
            $"Expected at least 6 intention sub-resources, found {intentionSubresources.Length}.");
        Assert.Contains("stateDiagram-applicationLifecycle.md", catalog, StringComparison.Ordinal);
        Assert.Contains("RMM Level 2", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("RMM Level 3", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("200", collection[4], StringComparison.Ordinal);
        Assert.Contains("keyset", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cursor", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("pageSize", catalog, StringComparison.Ordinal);
        Assert.Contains("hasNextPage", catalog, StringComparison.Ordinal);
        Assert.Contains("nextCursor", catalog, StringComparison.Ordinal);
    }

    [Fact]
    public void Check_ApplicationCollection_CursorPaginationAndApiStyles_ShouldBeSpecified()
    {
        var catalog = ReadCatalog();

        Assert.Contains("keyset", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cursor", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("pageSize", catalog, StringComparison.Ordinal);
        Assert.Contains("hasNextPage", catalog, StringComparison.Ordinal);
        Assert.Contains("nextCursor", catalog, StringComparison.Ordinal);
        Assert.Contains("requesterId", catalog, StringComparison.Ordinal);
        Assert.Contains("sortBy", catalog, StringComparison.Ordinal);
        Assert.Contains("sortOrder", catalog, StringComparison.Ordinal);
        Assert.Contains("AsNoTracking", catalog, StringComparison.Ordinal);
        Assert.Matches(@"(?i)(default|by default)[^.\r\n]{0,40}20", catalog);
        Assert.Matches(@"(?i)(maxPageSize|maximum page size)[^.\r\n]{0,40}100", catalog);
        Assert.Contains("gRPC", catalog, StringComparison.Ordinal);
        Assert.Contains("GraphQL", catalog, StringComparison.Ordinal);
        Assert.Contains("REST", catalog, StringComparison.Ordinal);
    }

    [Fact]
    public void Check_IdempotencyDesign_FourExecutionPathsAndAtomicPersistence_ShouldBeSpecified()
    {
        var catalog = ReadCatalog();

        foreach (var required in new[]
        {
            "Idempotency-Key",
            "UUID v4",
            "IdempotentRequests",
            "IdempotencyKey",
            "RequestPath",
            "RequestPayloadHash",
            "SHA-256",
            "char(64)",
            "Status",
            "ResponseStatusCode",
            "ResponseBodyJson",
            "CreatedAtUtc",
            "ExpiresAtUtc",
            "InProgress",
            "Completed",
            "Retry-After",
            "Idempotent-Replayed",
            "Polly",
            "same SQL transaction",
            "business intention",
            "deterministically",
            "before entering",
            "retry callback"
        })
        {
            Assert.Contains(required, catalog, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Matches(@"(?i)(24\s*hours|24-hour|24h)", catalog);
        Assert.Contains("409", catalog, StringComparison.Ordinal);
        Assert.Contains("422", catalog, StringComparison.Ordinal);
        Assert.Contains("idempotency.request_in_progress", catalog, StringComparison.Ordinal);
        Assert.Contains("idempotency.payload_mismatch", catalog, StringComparison.Ordinal);
        Assert.Contains("matching", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("payload mismatch", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("PRIMARY KEY", catalog, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("app_fulfillment.IdempotentRequests", catalog, StringComparison.Ordinal);
        Assert.Contains("task_mgmt.IdempotentRequests", catalog, StringComparison.Ordinal);
        Assert.Matches(@"(?is)never.{0,30}generated inside.{0,30}retry callback", catalog);

        var sequenceDiagram = ReadSequenceDiagram(catalog);
        foreach (var path in new[] { "Path 1", "Path 2", "Path 3", "Path 4" })
        {
            Assert.Contains(path, sequenceDiagram, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("CQRS handler", sequenceDiagram, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("InProgress", sequenceDiagram, StringComparison.Ordinal);
        Assert.Contains("Completed", sequenceDiagram, StringComparison.Ordinal);
        Assert.Contains("matching", sequenceDiagram, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Idempotent-Replayed", sequenceDiagram, StringComparison.Ordinal);
        Assert.Contains("409", sequenceDiagram, StringComparison.Ordinal);
        Assert.Contains("Retry-After", sequenceDiagram, StringComparison.Ordinal);
        Assert.Contains("422", sequenceDiagram, StringComparison.Ordinal);
        Assert.Contains("payload", sequenceDiagram, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Check_ProblemDetailsCatalog_StatusMappingAndPropagation_ShouldBeSpecified()
    {
        var catalog = ReadCatalog();

        foreach (var required in new[]
        {
            "application/problem+json",
            "type",
            "title",
            "status",
            "detail",
            "instance",
            "errorCode",
            "traceId",
            "errors",
            "traceparent",
            "503",
            "504",
            "400",
            "404",
            "409",
            "422",
            "500",
            "ERP_ACCOUNTING_PERIOD_CLOSED",
            "ERP_INSUFFICIENT_STUDENT_FUNDS",
            "request.invalid",
            "validation.contract_violation",
            "application.not_found",
            "application.state_conflict",
            "task.state_conflict",
            "task_not_found",
            "task_already_published",
            "empty_application_publish",
            "self_assignment_not_allowed",
            "application.modification_forbidden",
            "incomplete_tasks_in_application",
            "invalid_cart_application_selection",
            "application.platform_fee_not_applicable",
            "application.invalid_fee_amount",
            "task.invalid_cost",
            "task.task_amount_exceeded",
            "task.time_limit_reached",
            "idempotency.request_in_progress",
            "idempotency.payload_mismatch"
        })
        {
            Assert.Contains(required, catalog, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Matches(@"(?i)(retry|retries)[^.\r\n]{0,120}(Idempotency-Key|idempotency key)", catalog);
        Assert.Matches(@"(?is)(503|504).{0,180}(Idempotency-Key|idempotency key)", catalog);
        Assert.Matches(@"(?i)(never|must not|do not)[^.\r\n]{0,80}retry", catalog);
        Assert.Contains("stack trace", catalog, StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadCatalog()
    {
        var root = FindRepositoryRoot();
        var path = Path.Combine(root.FullName, CatalogRelativePath.Replace('/', Path.DirectorySeparatorChar));

        Assert.True(
            File.Exists(path),
            $"The LAB5 target document is not present yet: {CatalogRelativePath}. " +
            "These contract tests are expected to fail until the Stage 1 document is authored.");

        return File.ReadAllText(path);
    }

    private static DirectoryInfo FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "UniTask.slnx")))
            {
                return directory;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository root containing UniTask.slnx.");
    }

    private static (string[] Headers, List<string[]> Rows) ReadEndpointTable(string catalog)
    {
        var lines = catalog.Split(["\r\n", "\n"], StringSplitOptions.None);
        var headerIndex = Array.FindIndex(
            lines,
            line => line.Contains("Microservice", StringComparison.Ordinal)
                && line.Contains("HTTP Method & URI Path", StringComparison.Ordinal));

        Assert.True(headerIndex >= 0, "Could not find the REST endpoint catalog table.");
        var headers = SplitTableRow(lines[headerIndex]);
        var rows = new List<string[]>();

        for (var index = headerIndex + 2; index < lines.Length && lines[index].Contains('|'); index++)
        {
            var row = SplitTableRow(lines[index]);
            if (row.Length == headers.Length && row.Any(cell => cell.Length > 0))
            {
                rows.Add(row);
            }
        }

        return (headers, rows);
    }

    private static string[] SplitTableRow(string row) =>
        row.Trim().Trim('|').Split('|').Select(cell => cell.Trim().Trim('`')).ToArray();

    private static string ReadSequenceDiagram(string catalog)
    {
        var diagrams = Regex.Matches(
            catalog,
            @"```mermaid\s*(.*?)```",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);
        var sequenceDiagram = diagrams
            .Select(match => match.Groups[1].Value)
            .FirstOrDefault(diagram => diagram.Contains("sequenceDiagram", StringComparison.OrdinalIgnoreCase));

        Assert.False(sequenceDiagram is null, "Could not find a Mermaid sequence diagram for idempotency.");
        return sequenceDiagram!;
    }
}
