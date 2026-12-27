using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Services;
using TcgStockBot.WebApi.Extensions.Globalization;
using TcgStockBot.WebApi.Features.Lessons.Models.DTOs;
using TcgStockBot.WebApi.Features.Lessons.Repositories;
using TcgStockBot.WebApi.Features.Lessons.Services;

namespace TcgStockBot.UnitTest.Identity;

/// <summary>
/// What is taught is kept, listed and can be undone; nothing is ever deleted.
/// </summary>
public sealed class LessonServiceTests : IDisposable
{
    private readonly TestDataContext _data = new();
    private readonly LessonService _service;

    public LessonServiceTests() => _service = New();

    public void Dispose() => _data.Dispose();

    private LessonService New() => new(new LessonRepository(_data.Context), new GlobalizationHelper(), TimeProvider.System);

    private static LessonSaveRequest NotThis() => new() { Answer = LessonAnswer.NotThis, StoreName = "Shop", Title = "Pitch Black ETB Mystery", Url = "https://shop.example/m" };

    [Fact]
    public async Task Teach_Undo_AndBringBack()
    {
        var lesson = (await _service.SaveAsync(NotThis())).Result!;
        Assert.NotNull((await _service.BookAsync()).Find("any", "Shop", "Pitch Black ETB Mystery", "https://shop.example/m"));

        await _service.UndoAsync(new LessonUndoRequest { Id = lesson.Id });
        Assert.Null((await _service.BookAsync()).Find("any", "Shop", "Pitch Black ETB Mystery", "https://shop.example/m"));
        Assert.NotNull(Assert.Single((await New().ListAsync()).Result!).UndoneAt);   // still in the list, after a restart too

        await _service.UndoAsync(new LessonUndoRequest { Id = lesson.Id, Undone = false });
        Assert.NotNull((await _service.BookAsync()).Find("any", "Shop", "Pitch Black ETB Mystery", "https://shop.example/m"));
    }

    [Fact]
    public async Task ANewAnswer_ReplacesTheLast()
    {
        await _service.SaveAsync(NotThis());
        var right = NotThis();
        right.Answer = LessonAnswer.Right;
        await _service.SaveAsync(right);

        Assert.Equal(LessonAnswer.Right, (await _service.BookAsync()).Find(null, "Shop", "x", "https://shop.example/m")?.Answer);
        Assert.Equal(2, (await _service.ListAsync()).Result!.Count);
    }

    [Fact]
    public async Task Words_MustBeInTheTitle_AndOnlyHide()
    {
        var request = NotThis();
        request.Scope = LessonScope.Words;
        request.Words = "charizard";
        Assert.Equal(ServiceApiResponseStatus.ValidationProblems, (await _service.SaveAsync(request)).Status);

        request.Words = "Mystery";
        Assert.True((await _service.SaveAsync(request)).IsSuccess);

        request.Answer = LessonAnswer.Right;
        Assert.Equal(ServiceApiResponseStatus.ValidationProblems, (await _service.SaveAsync(request)).Status);
    }

    [Fact]
    public async Task Undo_OfSomethingUnknown_IsNotFound() =>
        Assert.Equal(ServiceApiResponseStatus.NotFound, (await _service.UndoAsync(new LessonUndoRequest { Id = "nope" })).Status);
}
