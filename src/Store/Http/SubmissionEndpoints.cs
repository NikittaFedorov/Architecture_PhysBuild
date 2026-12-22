using PhysBuild.Store.Storage.SavingRepo;

namespace PhysBuild.Store.Http;

internal static class SubmissionEndpoints
{
    public static async Task<IResult> UploadAsync(
        HttpRequest request, ISubmissionRepository repository,
        long maxFileSize, long maxRequestBodySize, CancellationToken cancellationToken)
    {
        if (!System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType)
            || !string.Equals(contentType.MediaType, "multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Problem(statusCode: StatusCodes.Status415UnsupportedMediaType,
                detail: "Send the submission as multipart/form-data.");
        }

        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken);
        }
        catch (InvalidDataException)
        {
            return Results.BadRequest(new { error = "Invalid multipart form." });
        }
        catch (BadHttpRequestException error) when (error.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Results.Problem(statusCode: error.StatusCode,
                detail: $"The request body exceeds {maxRequestBodySize} bytes.");
        }

        var studentValues = form["studentId"];
        var assignmentValues = form["assignmentId"];
        string? studentId = studentValues.Count == 1 ? studentValues[0]?.Trim() : null;
        string? assignmentId = assignmentValues.Count == 1 ? assignmentValues[0]?.Trim() : null;
        if (string.IsNullOrEmpty(studentId) || studentId.Length > 128 || studentId.Contains('\0') ||
            string.IsNullOrEmpty(assignmentId) || assignmentId.Length > 128 || assignmentId.Contains('\0'))
        {
            return Results.BadRequest(new { error = "Provide one studentId and one assignmentId, up to 128 characters each." });
        }

        if (form.Files.Count != 1 || form.Files.GetFile("file") is not { } file)
        {
            return Results.BadRequest(new { error = "Provide exactly one file in the file field." });
        }

        string fileName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 255 || fileName.Contains('\0'))
        {
            return Results.BadRequest(new { error = "Provide a file name up to 255 characters." });
        }

        if (file.Length > maxFileSize)
        {
            return Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge,
                detail: $"The file exceeds {maxFileSize} bytes.");
        }

        var content = new byte[(int)file.Length];
        using (var stream = file.OpenReadStream())
        {
            await stream.ReadExactlyAsync(content, cancellationToken);
        }

        var submission = new SubmissionUpload(studentId, assignmentId, fileName, content);
        SavedSubmission saved = repository.SaveSubmission(submission, cancellationToken);
        string artifactUrl = $"/submissions/{saved.SubmissionId}/artifact";
        var response = new { submissionId = saved.SubmissionId, artifactUrl };
        return saved.Created ? Results.Created(artifactUrl, response) : Results.Ok(response);
    }

    public static IResult List(HttpRequest request, ISubmissionRepository repository)
    {
        var values = request.Query["assignmentId"];
        string? assignmentId = values.Count == 1 ? values[0]?.Trim() : null;
        if (string.IsNullOrEmpty(assignmentId) || assignmentId.Length > 128 || assignmentId.Contains('\0'))
        {
            return Results.BadRequest(new { error = "Provide one assignmentId, up to 128 characters." });
        }

        return Results.Ok(repository.ListByAssignment(assignmentId));
    }

    public static IResult Download(long submissionId, ISubmissionRepository repository)
    {
        StoredArtifact? artifact = repository.FindArtifact(submissionId);
        return artifact is null
            ? Results.NotFound(new { error = "Submission not found." })
            : Results.File(artifact.Content, "application/octet-stream", artifact.FileName);
    }

    public static IResult ListAssignments(ISubmissionRepository repository) =>
        Results.Ok(repository.ListAssignments());
}

