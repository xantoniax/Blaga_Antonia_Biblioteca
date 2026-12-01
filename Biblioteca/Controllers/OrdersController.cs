using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;

public class OrdersController : Controller
{
    private readonly LibraryContext _context;

    public OrdersController(LibraryContext context)
    {
        _context = context;
    }

    // GET: Orders?customerId=3 — numele cititorului și titlul cărții,
    // sortat descrescător după dată, cu filtru după cititor
    public async Task<IActionResult> Index(int? customerId)
    {
        ViewData["CustomerFilter"] = new SelectList(
            await _context.Customer.OrderBy(c => c.Name).ToListAsync(),
            "CustomerID", "Name", customerId);

        IQueryable<Order> orders = _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .AsNoTracking();

        if (customerId != null)
            orders = orders.Where(o => o.CustomerID == customerId);

        return View(await orders.OrderByDescending(o => o.OrderDate).ToListAsync());
    }

    // GET: Orders/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var order = await _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.OrderID == id);
        if (order == null) return NotFound();
        return View(order);
    }

    
    private void PopulateDropdowns(int? customerId = null, int? bookId = null)
    {
        ViewData["CustomerID"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", customerId);
        ViewData["BookID"] = new SelectList(_context.Book.OrderBy(b => b.Title), "ID", "Title", bookId);
    }

    // GET: Orders/Create 
    public IActionResult Create()
    {
        PopulateDropdowns();
        return View(new Order { OrderDate = DateTime.Today });
    }

    // POST: Orders/Create 
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("CustomerID,BookID,OrderDate")] Order order)
    {
        
        ModelState.Remove(nameof(Order.Customer));
        ModelState.Remove(nameof(Order.Book));

        if (ModelState.IsValid)
        {
            _context.Add(order);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        PopulateDropdowns(order.CustomerID, order.BookID);
        return View(order);
    }

    // GET: Orders/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var order = await _context.Order.FindAsync(id);
        if (order == null) return NotFound();
        PopulateDropdowns(order.CustomerID, order.BookID);
        return View(order);
    }

    // POST: Orders/Edit/5 
    [HttpPost, ActionName("Edit"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPost(int? id)
    {
        if (id == null) return NotFound();
        var orderToUpdate = await _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .FirstOrDefaultAsync(o => o.OrderID == id);
        if (orderToUpdate == null) return NotFound();

        if (await TryUpdateModelAsync(orderToUpdate, "",
                o => o.CustomerID, o => o.BookID, o => o.OrderDate))
        {
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        PopulateDropdowns(orderToUpdate.CustomerID, orderToUpdate.BookID);
        return View(orderToUpdate);
    }

    // GET: Orders/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();
        var order = await _context.Order
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.OrderID == id);
        if (order == null) return NotFound();
        return View(order);
    }

    // POST: Orders/Delete/5
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var order = await _context.Order.FindAsync(id);
        if (order != null) _context.Order.Remove(order);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}