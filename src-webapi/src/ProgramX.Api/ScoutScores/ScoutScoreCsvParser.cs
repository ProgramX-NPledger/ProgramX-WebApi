using System.Text;

namespace ProgramX.Api.ScoutScores;

public sealed record ParsedScoutScoreCsvRow(
    int RowNumber,
    string Date,
    string Member,
    string Reason,
    string? Details,
    IReadOnlyList<string> Errors);

public static class ScoutScoreCsvParser
{
    public static IReadOnlyList<ParsedScoutScoreCsvRow> Parse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new ScoutScoreValidationException("The CSV file is empty.");

        if (content[0] == '\uFEFF')
            content = content[1..];

        var records = ParseRecords(content);
        if (records.Count == 0)
            throw new ScoutScoreValidationException("The CSV file is empty.");

        var header = records[0];
        var expectedHeaders = new[] { "Date", "Member", "Reason", "Notes" };
        if (header.Count != expectedHeaders.Length)
            throw new ScoutScoreValidationException("The CSV header must contain Date, Member, Reason, and Notes.");

        var indexes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < header.Count; index++)
        {
            var name = header[index].Trim();
            if (!expectedHeaders.Contains(name, StringComparer.OrdinalIgnoreCase) || !indexes.TryAdd(name, index))
                throw new ScoutScoreValidationException("The CSV header must contain Date, Member, Reason, and Notes exactly once.");
        }

        if (expectedHeaders.Any(name => !indexes.ContainsKey(name)))
            throw new ScoutScoreValidationException("The CSV header must contain Date, Member, Reason, and Notes exactly once.");

        var result = new List<ParsedScoutScoreCsvRow>();
        for (var recordIndex = 1; recordIndex < records.Count; recordIndex++)
        {
            var fields = records[recordIndex];
            if (fields.All(string.IsNullOrWhiteSpace))
                continue;
            if (result.Count == 1000)
                throw new ScoutScoreValidationException("A CSV import may contain no more than 1,000 rows.");

            var errors = new List<string>();
            if (fields.Count != expectedHeaders.Length)
                errors.Add($"Expected {expectedHeaders.Length} columns but found {fields.Count}.");

            string Field(string name)
            {
                var index = indexes[name];
                return index < fields.Count ? fields[index].Trim() : string.Empty;
            }

            result.Add(new ParsedScoutScoreCsvRow(
                recordIndex + 1,
                Field("Date"),
                Field("Member"),
                Field("Reason"),
                string.IsNullOrWhiteSpace(Field("Notes")) ? null : Field("Notes"),
                errors));
        }

        return result;
    }

    private static List<List<string>> ParseRecords(string content)
    {
        var records = new List<List<string>>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var quoteClosed = false;

        void AddField()
        {
            fields.Add(field.ToString());
            field.Clear();
            quoteClosed = false;
        }

        void AddRecord()
        {
            AddField();
            records.Add(fields);
            fields = [];
        }

        for (var index = 0; index < content.Length; index++)
        {
            var character = content[index];
            if (inQuotes)
            {
                if (character == '"' && index + 1 < content.Length && content[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else if (character == '"')
                {
                    inQuotes = false;
                    quoteClosed = true;
                }
                else
                {
                    field.Append(character);
                }
                continue;
            }

            if (quoteClosed)
            {
                if (character == ',')
                    AddField();
                else if (character is '\r' or '\n')
                {
                    if (character == '\r' && index + 1 < content.Length && content[index + 1] == '\n')
                        index++;
                    AddRecord();
                }
                else
                    throw new ScoutScoreValidationException("The CSV contains invalid text after a quoted field.");
                continue;
            }

            if (character == '"' && field.Length == 0)
                inQuotes = true;
            else if (character == ',')
                AddField();
            else if (character is '\r' or '\n')
            {
                if (character == '\r' && index + 1 < content.Length && content[index + 1] == '\n')
                    index++;
                AddRecord();
            }
            else if (character == '"')
                throw new ScoutScoreValidationException("The CSV contains a quote in an unquoted field.");
            else
                field.Append(character);
        }

        if (inQuotes)
            throw new ScoutScoreValidationException("The CSV contains an unterminated quoted field.");
        if (field.Length > 0 || fields.Count > 0 || quoteClosed)
            AddRecord();
        return records;
    }
}
