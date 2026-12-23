using Microsoft.EntityFrameworkCore;

namespace vrcxAvatarAPIWebServer
{
    public class Avatar
    {
        public string id  { get; set; }
        public string imageUrl { get; set; }
        public string name { get; set; }
        public string description { get; set; }
        public string authorName { get; set; }
        public string authorId { get; set; }
        public string releaseStatus { get; set; }
        public string thumbnailImageUrl { get; set; }
    }
    public class AvatarDbContext : DbContext
    {
        public AvatarDbContext(DbContextOptions<AvatarDbContext> options) : base(options) { }

        public DbSet<Avatar> avatardb { get; set; }
    }

    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
            builder.Services.AddOpenApi();
            
            builder.Services.AddDbContext<AvatarDbContext>(options =>
                options.UseSqlite("Data Source=db.db"));
            
            var app = builder.Build();
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
            }

            app.UseHttpsRedirection();

            app.MapGet("/search/vrcx", async (
                AvatarDbContext db,
                string? search = null,
                int? n = null,
                int? limit = null) =>
            {
                try
                {
                    List<Avatar> result;
                    int maxResults = n ?? limit ?? 100;
                    if (search is not null) {
                        if (search.StartsWith("???")) result = await db.avatardb.OrderBy(_ => EF.Functions.Random()).Take(maxResults).ToListAsync();
                        else if (search.StartsWith("!!!")) result = await db.avatardb.Take(maxResults).ToListAsync();
                        else if (search.StartsWith("avtr_")) result = await db.avatardb.Where(a => a.id == search).Take(maxResults).ToListAsync();
                        else if (search.StartsWith("usr_")) result = await db.avatardb.Where(a => a.authorId == search).Take(maxResults).ToListAsync();
                        else { var like = search.ToLower(); result = await db.avatardb.Where(a => a.name.ToLower().Contains(like) || a.description.ToLower().Contains(like)).Take(maxResults).ToListAsync(); }
                    } else return Results.Ok(new List<Avatar>());
                    return Results.Ok(result);
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine($"Uh oh!!! avatar searching failed :/ {e.Message}");
                    return Results.Ok(new List<Avatar>());
                }
            });

            //app.MapPost("/db/avatar", );
            app.Run();
        }
        
        
    }
}
