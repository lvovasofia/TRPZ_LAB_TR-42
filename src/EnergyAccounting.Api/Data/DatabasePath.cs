namespace EnergyAccounting.Api.Data;

public static class DatabasePath
{
    public const string EnvironmentVariable = "MEALPLANNER_DB";

    public static string Get()
    {
        var custom = Environment.GetEnvironmentVariable(EnvironmentVariable);
        var path = string.IsNullOrWhiteSpace(custom)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MealPlanner",
                "mealplanner.db")
            : Path.GetFullPath(custom);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    public static string ConnectionString() => $"Data Source={Get()}";
}