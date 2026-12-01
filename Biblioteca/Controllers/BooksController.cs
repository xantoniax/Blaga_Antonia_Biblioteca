using Microsoft.AspNetCore.Mvc;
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
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null)
        {
            return NotFound();
        }

        return View(book);
    }

    // GET: BOOKS/Create
    public IActionResult Create()
    {
        return View();
    }

    // POST: BOOKS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ID,Title,Year,Price,Description,AuthorID,Author,GenreID,Genre,Orders,Publishers")] Book book)
    {
        if (ModelState.IsValid)
        {
            _context.Add(book);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        return View(book);
    }


    // GET: Books/Edit/5  — construim ViewModel-ul din carte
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
        return View(vm);
    }


  
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BookEditViewModel vm)
    {
        if (id != vm.ID) return NotFound();
        if (!ModelState.IsValid) return View(vm);

        var book = await _context.Book.FindAsync(id);
        if (book is null) return NotFound();


        book.Title = vm.Title;
        book.Year = vm.Year;
        book.Price = vm.Price;
        book.Description = vm.Description;
        book.AuthorID = vm.AuthorID;
        book.GenreID = vm.GenreID;

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // GET: BOOKS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null)
        {
            return NotFound();
        }

        return View(book);
    }

    // POST: BOOKS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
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

    private bool BookExists(int? id)
    {
        return _context.Book.Any(e => e.ID == id);
    }
}
