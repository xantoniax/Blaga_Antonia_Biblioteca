using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;
using System.Diagnostics;
using Microsoft.Extensions.ML;
public class BooksController : Controller
{
    private readonly LibraryContext _context;
    private readonly ILogger<BooksController> _logger;
    private readonly DocumentIndex _index;                       // Î9 · A1

    public BooksController(LibraryContext context, ILogger<BooksController> logger,
                           DocumentIndex index)                  // Î9 · A1
    {
        _context = context;
        _logger = logger;
        _index = index;                                          // Î9 · A1
    }

    // GET: Books 
    public async Task<IActionResult> Index(string? sortOrder, string? currentFilter,
                                           string? searchString, int? pageNumber,
                                           int? yearFrom, int? yearTo)
    {
        ViewData["CurrentSort"] = sortOrder;
        ViewData["TitleSortParm"] = sortOrder == "title" ? "title_desc" : "title";
        ViewData["PriceSortParm"] = sortOrder == "price" ? "price_desc" : "price";
        ViewData["AuthorSortParm"] = sortOrder == "author" ? "author_desc" : "author";

        if (searchString != null) pageNumber = 1;
        else searchString = currentFilter;
        ViewData["CurrentFilter"] = searchString;

        ViewData["YearFrom"] = yearFrom;
        ViewData["YearTo"] = yearTo;

        var books = _context.Book.AsQueryable();

        if (!string.IsNullOrEmpty(searchString))
            books = books.Where(b => b.Title.Contains(searchString));
        if (yearFrom != null)
            books = books.Where(b => b.Year >= yearFrom);
        if (yearTo != null)
            books = books.Where(b => b.Year <= yearTo);

        books = sortOrder switch
        {
            "title" => books.OrderBy(b => b.Title),
            "title_desc" => books.OrderByDescending(b => b.Title),
            "price" => books.OrderBy(b => b.Price),
            "price_desc" => books.OrderByDescending(b => b.Price),
            "author" => books.OrderBy(b => b.Author!.LastName).ThenBy(b => b.Author!.FirstName),
            "author_desc" => books.OrderByDescending(b => b.Author!.LastName).ThenByDescending(b => b.Author!.FirstName),
            _ => books.OrderByDescending(b => b.Year)
        };

        var rows = books.Select(b => new BookListItem(b.ID, b.Title,
                b.Author != null ? b.Author.FirstName + " " + b.Author.LastName : "",
                b.Genre != null ? b.Genre.Name : "",
                b.Price, b.Orders.Count));

        const int pageSize = 7;
        return View(await PaginatedList<BookListItem>.CreateAsync(rows, pageNumber ?? 1, pageSize));
    }

    // GET: Books/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var book = await _context.Book
            .Include(b => b.Author)
            .Include(b => b.Genre)
            .Include(b => b.Orders).ThenInclude(o => o.Customer)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null) return NotFound();

        return View(book);
    }

    private void PopulateDropdowns(int? authorId = null, int? genreId = null)
    {
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName", authorId);
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name", genreId);
    }

    // GET: Books/Create
    public IActionResult Create()
    {
        PopulateDropdowns();
        return View();
    }

    // POST: Books/Create
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Title,Year,Price,Description,AuthorID,GenreID")] Book book)
    {
        if (ModelState.IsValid)
        {
            _context.Add(book);
            await _context.SaveChangesAsync();
            await _index.IndexBookAsync(_context, book.ID);      // Î9 · A1
            return RedirectToAction(nameof(Index));
        }
        PopulateDropdowns(book.AuthorID, book.GenreID);
        return View(book);
    }

    // GET: Books/Edit/5 
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var book = await _context.Book.FindAsync(id);
        if (book == null) return NotFound();

        var vm = new BookEditViewModel
        {
            ID = book.ID,
            Title = book.Title,
            Year = book.Year,
            Price = book.Price,
            Description = book.Description,
            AuthorID = book.AuthorID,
            GenreID = book.GenreID
        };
        PopulateDropdowns(vm.AuthorID, vm.GenreID);
        return View(vm);
    }

    // POST: Books/Edit/5 
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BookEditViewModel vm)
    {
        if (id != vm.ID) return NotFound();
        if (!ModelState.IsValid)
        {
            PopulateDropdowns(vm.AuthorID, vm.GenreID);
            return View(vm);
        }

        var book = await _context.Book.FindAsync(id);
        if (book is null) return NotFound();

        book.Title = vm.Title;
        book.Year = vm.Year;
        book.Price = vm.Price;
        book.Description = vm.Description;
        book.AuthorID = vm.AuthorID;
        book.GenreID = vm.GenreID;

        await _context.SaveChangesAsync();
        await _index.IndexBookAsync(_context, book.ID);          // Î9 · A1
        return RedirectToAction(nameof(Index));
    }

    // GET: Books/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null) return NotFound();

        return View(book);
    }

    // POST: Books/Delete/5
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var book = await _context.Book.FindAsync(id);
        if (book != null)
        {
            _context.Book.Remove(book);
        }

        await _context.SaveChangesAsync();
        if (id is int bookId) await _index.RemoveBookAsync(bookId);   // Î9 · A1
        return RedirectToAction(nameof(Index));
    }

    public record SuggestGenreRequest(string Description);

    [HttpPost]
    public IActionResult SuggestGenre([FromBody] SuggestGenreRequest req,
        [FromServices] PredictionEnginePool<BookText, GenrePrediction> pool)
    {
        if (string.IsNullOrWhiteSpace(req.Description))
            return BadRequest("Descrierea este goală.");

        var p = pool.Predict("GenreClassifier", new BookText { Description = req.Description });
        return Json(new { genre = p.Genre, confidence = p.Score.Max() });
    }
}