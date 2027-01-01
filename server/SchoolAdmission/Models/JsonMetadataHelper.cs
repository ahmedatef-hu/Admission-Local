using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using SchoolAdmission.DTOs;

namespace SchoolAdmission.Models;

public static class JsonMetadataHelper
{
    // .NET 8 requires TypeInfoResolver to be set on JsonSerializerOptions before it is frozen.
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver()
    };

    /// <summary>
    /// Safely gets a string property value from a JSON metadata string.
    /// Handles null, empty, or malformed JSON gracefully.
    /// </summary>
    public static string? GetProperty(string? rawJson, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return null;

        try
        {
            var node = JsonNode.Parse(rawJson);
            if (node is JsonObject obj && obj.TryGetPropertyValue(propertyName, out var propNode) && propNode != null)
            {
                return propNode.ToString();
            }
        }
        catch
        {
            // Defensive: invalid JSON returns null without throwing exception
        }

        return null;
    }

    /// <summary>
    /// Safely merges a property key/value into an existing JSON metadata string,
    /// preserving all existing or future JSON properties.
    /// </summary>
    public static string MergeProperty(string? rawJson, string propertyName, object? propertyValue)
    {
        JsonObject jsonObj;

        if (!string.IsNullOrWhiteSpace(rawJson))
        {
            try
            {
                var parsedNode = JsonNode.Parse(rawJson);
                if (parsedNode is not JsonObject parsedObj)
                {
                    throw new InvalidOperationException("Profile metadata is not a JSON object.");
                }
                jsonObj = parsedObj;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                throw new InvalidOperationException("Profile metadata contains invalid JSON and cannot be updated safely.", ex);
            }
        }
        else
        {
            jsonObj = new JsonObject();
        }

        if (propertyValue == null)
        {
            jsonObj.Remove(propertyName);
        }
        else
        {
            jsonObj[propertyName] = JsonValue.Create(propertyValue);
        }

        return jsonObj.ToJsonString(JsonOpts);
    }

    /// <summary>
    /// Extracts the list of interview evaluations from the Metadata JSON string.
    /// Returns an empty list if Metadata is null, empty, or does not contain evaluations.
    /// </summary>
    public static List<InterviewEvaluationDTO> GetInterviewEvaluations(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return new List<InterviewEvaluationDTO>();

        try
        {
            var node = JsonNode.Parse(rawJson);
            if (node is JsonObject obj && obj.TryGetPropertyValue("interviewEvaluations", out var evalsNode) && evalsNode is JsonArray arr)
            {
                var list = new List<InterviewEvaluationDTO>();
                foreach (var item in arr)
                {
                    if (item is JsonObject evalObj)
                    {
                        list.Add(new InterviewEvaluationDTO
                        {
                            InterviewScoreId = evalObj.TryGetPropertyValue("interviewScoreId", out var scoreIdNode) && scoreIdNode != null ? Convert.ToInt64(scoreIdNode.ToString()) : 0,
                            InterviewerId = evalObj.TryGetPropertyValue("interviewerId", out var interviewerIdNode) && interviewerIdNode != null ? Convert.ToInt64(interviewerIdNode.ToString()) : 0,
                            InterviewLab = evalObj.TryGetPropertyValue("interviewLab", out var labNode) && labNode != null ? Convert.ToInt32(labNode.ToString()) : 1,
                            PresentationSkills = evalObj.TryGetPropertyValue("presentationSkills", out var presNode) && presNode != null ? Convert.ToDouble(presNode.ToString()) : 0,
                            TechnicalSoftwareSkills = evalObj.TryGetPropertyValue("technicalSoftwareSkills", out var techNode) && techNode != null ? Convert.ToDouble(techNode.ToString()) : 0,
                            ProblemSolvingLogicalThinking = evalObj.TryGetPropertyValue("problemSolvingLogicalThinking", out var psNode) && psNode != null ? Convert.ToDouble(psNode.ToString()) : 0,
                            CommunicationTeamwork = evalObj.TryGetPropertyValue("communicationTeamwork", out var commNode) && commNode != null ? Convert.ToDouble(commNode.ToString()) : 0
                        });
                    }
                }
                return list;
            }
        }
        catch
        {
            // Defensive: invalid JSON returns empty list
        }

        return new List<InterviewEvaluationDTO>();
    }

    /// <summary>
    /// Merges an interview evaluation object into the 'interviewEvaluations' array inside the Metadata JSON string.
    /// If an evaluation with the same interviewScoreId (or interviewerId) exists, it updates it.
    /// Otherwise, it appends the new evaluation.
    /// Preserves all root-level metadata properties.
    /// </summary>
    public static string UpsertInterviewEvaluation(string? rawJson, InterviewEvaluationDTO eval)
    {
        JsonObject jsonObj;

        if (!string.IsNullOrWhiteSpace(rawJson))
        {
            try
            {
                var parsedNode = JsonNode.Parse(rawJson);
                if (parsedNode is not JsonObject parsedObj)
                {
                    throw new InvalidOperationException("Profile metadata is not a JSON object.");
                }
                jsonObj = parsedObj;
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                throw new InvalidOperationException("Profile metadata contains invalid JSON and cannot be updated safely.", ex);
            }
        }
        else
        {
            jsonObj = new JsonObject();
        }

        JsonArray evaluationsArray;
        if (jsonObj.TryGetPropertyValue("interviewEvaluations", out var node) && node is JsonArray existingArray)
        {
            evaluationsArray = existingArray;
        }
        else
        {
            evaluationsArray = new JsonArray();
            jsonObj["interviewEvaluations"] = evaluationsArray;
        }

        JsonObject? targetEvalObj = null;
        foreach (var item in evaluationsArray)
        {
            if (item is JsonObject obj)
            {
                if (eval.InterviewScoreId > 0 && obj.TryGetPropertyValue("interviewScoreId", out var scoreIdNode) && scoreIdNode != null && Convert.ToInt64(scoreIdNode.ToString()) == eval.InterviewScoreId)
                {
                    targetEvalObj = obj;
                    break;
                }
                if (eval.InterviewScoreId == 0 && obj.TryGetPropertyValue("interviewerId", out var interviewerIdNode) && interviewerIdNode != null && Convert.ToInt64(interviewerIdNode.ToString()) == eval.InterviewerId)
                {
                    targetEvalObj = obj;
                    break;
                }
            }
        }

        if (targetEvalObj == null)
        {
            targetEvalObj = new JsonObject();
            evaluationsArray.Add(targetEvalObj);
        }

        targetEvalObj["interviewScoreId"] = eval.InterviewScoreId;
        targetEvalObj["interviewerId"] = eval.InterviewerId;
        targetEvalObj["interviewLab"] = eval.InterviewLab;
        targetEvalObj["presentationSkills"] = eval.PresentationSkills;
        targetEvalObj["technicalSoftwareSkills"] = eval.TechnicalSoftwareSkills;
        targetEvalObj["problemSolvingLogicalThinking"] = eval.ProblemSolvingLogicalThinking;
        targetEvalObj["communicationTeamwork"] = eval.CommunicationTeamwork;

        return jsonObj.ToJsonString(JsonOpts);
    }
}
