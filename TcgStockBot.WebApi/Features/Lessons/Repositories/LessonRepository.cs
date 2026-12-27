using TcgStockBot.WebApi.Extensions.Data;
using TcgStockBot.WebApi.Features.Lessons.Models.Entities;

namespace TcgStockBot.WebApi.Features.Lessons.Repositories;

/// <summary>
/// Data access for the lessons.
/// </summary>
internal interface ILessonRepository
{
    /// <summary>Lists every lesson, undone ones included, newest first.</summary>
    /// <returns>The lessons.</returns>
    Task<List<Lesson>> ListAsync();

    /// <summary>Changes the lessons, one change at a time.</summary>
    /// <param name="change">Receives a copy of the list and changes it.</param>
    /// <returns>The task.</returns>
    Task WriteAsync(Action<List<Lesson>> change);
}

/// <summary>
/// <see cref="ILessonRepository"/> over lessons.json, kept in memory: it is read for every product list.
/// </summary>
/// <param name="dataContext">Data files.</param>
internal sealed class LessonRepository(BotDataContext dataContext) : RepositoryBase(dataContext), ILessonRepository
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private List<Lesson>? _lessons;

    /// <inheritdoc />
    public async Task<List<Lesson>> ListAsync()
    {
        await _lock.WaitAsync();
        try
        {
            return JsonFile.Clone(await LoadAsync());
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task WriteAsync(Action<List<Lesson>> change)
    {
        await _lock.WaitAsync();
        try
        {
            var lessons = JsonFile.Clone(await LoadAsync());
            change(lessons);
            await JsonFile.WriteAsync(DataContext.LessonsPath, lessons, CancellationToken.None);
            _lessons = lessons;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<List<Lesson>> LoadAsync() =>
        _lessons ??= await JsonFile.ReadAsync<List<Lesson>>(DataContext.LessonsPath, CancellationToken.None) ?? [];
}
