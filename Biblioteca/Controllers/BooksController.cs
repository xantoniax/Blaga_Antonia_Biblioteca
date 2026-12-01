using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;
using System.Diagnostics;

public class BooksController : Controller
{
    private readonly LibraryContext _context;
    private readonly ILogger<BooksController> _logger;

    public BooksController(LibraryContext context, ILogger<BooksController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // GET: Books?varianta=A | B | C | D   (Misiunea 1)
    public async Task<IActionResult> Index(string varianta = "D")
    {
        var sw = Stopwatch.StartNew();
        List<BookRow> rows;

        switch (varianta)
        {
            case "A": // ---------- A · fără Include ----------
                {
                    var books = await _context.Book.ToListAsync();
                    rows = books.Select(b => new BookRow(b.Title,
                        b.Author?.LastName ?? "(gol)", b.Orders.Count)).ToList();
                    break;
                }
            case "B": // ---------- B · eager loading ----------
                {
                    var books = await _context.Book
                        .Include(b => b.Author).Include(b => b.Orders)
                        .ToListAsync();
                    rows = books.Select(b => new BookRow(b.Title,
                        b.Author?.LastName ?? "(gol)", b.Orders.Count)).ToList();
                    break;
                }
            case "C": // ---------- C · încărcare explicită în buclă ----------
                {
                    var books = await _context.Book.ToListAsync();
                    foreach (var b in books)
                    {
                        var e = _context.Entry(b);
                        await e.Reference(x => x.Author).LoadAsync();
                        await e.Collection(x => x.Orders).LoadAsync();
                    }
                    rows = books.Select(b => new BookRow(b.Title,
                        b.Author?.LastName ?? "(gol)", b.Orders.Count)).ToList();
                    break;
                }
            default: // ---------- D · proiecție ----------
                {
                    rows = await _context.Book
                        .Select(b => new BookRow(b.Title,
                            b.Author!.FirstName + " " + b.Author.LastName,
                            b.Orders.Count))
                        .ToListAsync();
                    break;
                }
        }

        _logger.LogInformation("Index varianta {V}: {Ms} ms", varianta, sw.ElapsedMilliseconds);
        return View(rows);
    }

    // GET: Books/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null) return NotFound();

        return View(book);
    }

    // listele pentru dropdown-uri (autor cu nume complet, gen)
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

    // POST: Books/Create — [Bind] e potrivit la Create
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Title,Year,Price,Description,AuthorID,GenreID")] Book book)
    {
        if (ModelState.IsValid)
        {
            _context.Add(book);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        PopulateDropdowns(book.AuthorID, book.GenreID);
        return View(book);
    }

    // GET: Books/Edit/5 — construim ViewModel-ul din carte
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

    // POST: Books/Edit/5 — APĂRAREA 2: ViewModel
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

        // copiem explicit doar câmpurile permise
        book.Title = vm.Title;
        book.Year = vm.Year;
        book.Price = vm.Price;
        book.Description = vm.Description;
        book.AuthorID = vm.AuthorID;
        book.GenreID = vm.GenreID;

        await _context.SaveChangesAsync();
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
        return RedirectToAction(nameof(Index));
    }
}