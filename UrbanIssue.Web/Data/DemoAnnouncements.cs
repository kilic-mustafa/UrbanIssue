using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Models;

namespace UrbanIssue.Web.Data;

public static class DemoAnnouncements
{
    public record Example(string Key, string Institution, string? District, string Title, string Body, string TitleEn, string BodyEn);

    public static readonly Example[] Examples =
    [
        new("bus", "Manisa Büyükşehir Belediyesi", null,
            "12 numaralı otobüs hattında geçici güzergâh değişikliği",
            "Yol çalışması nedeniyle 12 numaralı hat 09.00–17.00 arasında Cumhuriyet Meydanı yerine Kültür Merkezi durağını kullanacak.",
            "Temporary diversion on bus route 12",
            "Roadworks will divert route 12 from Cumhuriyet Square to the Cultural Centre stop between 09:00 and 17:00."),
        new("water", "MASKİ", "Yunusemre",
            "Laleli Mahallesi’nde su hattı bakımı",
            "Ana vanaların yenilenmesi sırasında 10.00–14.00 arasında su basıncı düşebilir. Çalışma sonrasında basınç kademeli olarak normale dönecek.",
            "Water main maintenance in Laleli",
            "Water pressure may drop between 10:00 and 14:00 while the main valves are replaced. Pressure will return to normal gradually."),
        new("street", "Şehzadeler Belediyesi", "Şehzadeler",
            "Çarşıda kaldırım yenileme çalışması",
            "Çarşı girişindeki kaldırım yenileniyor. Yayalar için karşı kaldırımda geçici bir geçiş yolu ayrıldı.",
            "Pavement repairs at the market entrance",
            "The pavement at the market entrance is being replaced. Please use the temporary pedestrian route across the street."),
        new("park", "Yunusemre Belediyesi", "Yunusemre",
            "Mesir Parkı oyun alanı bakıma alındı",
            "Oyun gruplarının zemini yenileniyor. Yürüyüş yolu ve dinlenme alanları açık kalacak.",
            "Playground maintenance in Mesir Park",
            "The playground surface is being replaced. Walking paths and seating areas will remain open."),
        new("lighting", "GDZ Elektrik Dağıtım", "Şehzadeler",
            "Sokak aydınlatmalarında gece kontrolü",
            "Ekipler 21.00–23.00 arasında arızalı armatürleri değiştirecek. Bazı sokaklarda aydınlatma kısa süreli kesilebilir.",
            "Evening street light inspections",
            "Crews will replace faulty lamps from 21:00 to 23:00. Street lighting may be interrupted briefly."),
        new("road", "Karayolları Manisa Şube Şefliği", "Yunusemre",
            "Çevre yolunda tek şerit uygulaması",
            "Asfalt yenileme çalışması sırasında sağ şerit kapalı olacak. Geçici hız sınırı ve yönlendirme levhalarını takip edin.",
            "Lane closure on the ring road",
            "The right lane will close for resurfacing. Follow the temporary speed limits and diversion signs.")
    ];

    public static async Task SeedAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var existing = await db.Announcements.Where(a => a.DemoKey != null).ToListAsync(ct);
        var institutions = await db.Institutions.Where(i => i.IsActive).ToListAsync(ct);
        var districts = await db.Districts.Where(d => d.City.Name == "Manisa").ToListAsync(ct);
        foreach (var e in Examples)
        {
            var previous = existing.Find(a => a.DemoKey == e.Key);
            if (previous != null)
            {
                if (!previous.Withdrawn && previous.EndsAt <= now) previous.EndsAt = now.AddDays(7);
                continue;
            }
            var institution = institutions.Find(i => i.Name == e.Institution);
            var district = districts.Find(d => d.Name == e.District);
            if (institution == null || (e.District != null && district == null)) continue;
            db.Announcements.Add(new Announcement
            {
                DemoKey = e.Key, Title = e.Title, Body = e.Body, TitleEn = e.TitleEn, BodyEn = e.BodyEn,
                InstitutionId = institution.Id, DistrictId = district?.Id,
                CreatedAt = now.AddMinutes(-Array.IndexOf(Examples, e)), EndsAt = now.AddDays(7)
            });
        }
        await db.SaveChangesAsync(ct);
    }
}
