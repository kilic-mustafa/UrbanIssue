/* UrbanIssue demo — mock data. In the real app: PostgreSQL + DbSeeder (PROJECT_PLAN §11.2). */
(function () {
  const now = Date.now();
  const DAY = 86400000;
  // days ago (+ hours) → ISO
  const ago = (days, hour) => {
    const d = new Date(now - days * DAY);
    if (hour !== undefined) d.setHours(Math.floor(hour), Math.round((hour % 1) * 60), 0, 0);
    return d.toISOString();
  };

  const categories = [
    { id: 1,  tr: "Çöp ve Atık", en: "Rubbish & Waste", icon: "bi-trash3", tone: "mint", sort: 1, active: true },
    { id: 2,  tr: "Grafiti ve Vandalizm", en: "Graffiti & Vandalism", icon: "bi-brush", tone: "violet", sort: 2, active: true },
    { id: 3,  tr: "Yol ve Çukur", en: "Roads & Potholes", icon: "bi-cone-striped", tone: "coral", sort: 3, active: true },
    { id: 4,  tr: "Kaldırım ve Yaya Yolu", en: "Pavement & Footpath", icon: "bi-person-walking", tone: "sun", sort: 4, active: true },
    { id: 5,  tr: "Su ve Kanalizasyon", en: "Water & Sewerage", icon: "bi-droplet", tone: "blue", sort: 5, active: true },
    { id: 6,  tr: "Sokak Aydınlatması", en: "Street Lighting", icon: "bi-lightbulb", tone: "sun", sort: 6, active: true },
    { id: 7,  tr: "Park ve Yeşil Alan", en: "Parks & Green Spaces", icon: "bi-tree", tone: "mint", sort: 7, active: true },
    { id: 8,  tr: "Trafik İşareti ve Sinyalizasyon", en: "Traffic Signs & Signals", icon: "bi-sign-stop", tone: "coral", sort: 8, active: true },
    { id: 9,  tr: "Terk Edilmiş Araç", en: "Abandoned Vehicle", icon: "bi-car-front", tone: "violet", sort: 9, active: true, defaultInstitutionId: 1 },
    { id: 10, tr: "Gürültü", en: "Noise", icon: "bi-volume-up", tone: "blue", sort: 10, active: true },
    { id: 11, tr: "Diğer", en: "Other", icon: "bi-three-dots", tone: "blue", sort: 11, active: true, defaultInstitutionId: 1 }
  ];

  // Pilot city: Manisa and its 17 districts only (approximate center coordinates)
  const cities = [{ id: 45, name: "Manisa" }];
  const districts = [
    { id: 1, cityId: 45, name: "Ahmetli", lat: 38.518, lng: 27.938 },
    { id: 2, cityId: 45, name: "Akhisar", lat: 38.918, lng: 27.840 },
    { id: 3, cityId: 45, name: "Alaşehir", lat: 38.350, lng: 28.517 },
    { id: 4, cityId: 45, name: "Demirci", lat: 39.046, lng: 28.658 },
    { id: 5, cityId: 45, name: "Gölmarmara", lat: 38.713, lng: 27.915 },
    { id: 6, cityId: 45, name: "Gördes", lat: 38.933, lng: 28.289 },
    { id: 7, cityId: 45, name: "Kırkağaç", lat: 39.106, lng: 27.670 },
    { id: 8, cityId: 45, name: "Köprübaşı", lat: 38.749, lng: 28.404 },
    { id: 9, cityId: 45, name: "Kula", lat: 38.547, lng: 28.649 },
    { id: 10, cityId: 45, name: "Salihli", lat: 38.483, lng: 28.139 },
    { id: 11, cityId: 45, name: "Sarıgöl", lat: 38.240, lng: 28.696 },
    { id: 12, cityId: 45, name: "Saruhanlı", lat: 38.733, lng: 27.566 },
    { id: 13, cityId: 45, name: "Selendi", lat: 38.744, lng: 28.869 },
    { id: 14, cityId: 45, name: "Soma", lat: 39.186, lng: 27.605 },
    { id: 15, cityId: 45, name: "Şehzadeler", lat: 38.616, lng: 27.442 },
    { id: 16, cityId: 45, name: "Turgutlu", lat: 38.500, lng: 27.700 },
    { id: 17, cityId: 45, name: "Yunusemre", lat: 38.622, lng: 27.398 }
  ];

  const institutions = [
    { id: 1, logo: "img/logos/mbb.png", name: "Manisa Büyükşehir Belediyesi", short: "MBB", description: "Ana arterler, yol bakım-onarım, trafik işaret ve sinyalizasyon.", email: "iletisim@mbb.urbanissue.io", phone: "0236 000 00 01", tone: "blue", active: true, createdAt: ago(120) },
    { id: 2, logo: "img/logos/yunusemre.png", name: "Yunusemre Belediyesi", short: "YEB", description: "Temizlik işleri, park-bahçeler, kaldırım ve çevre düzeni.", email: "iletisim@yunusemre.urbanissue.io", phone: "0236 000 00 02", tone: "mint", active: true, createdAt: ago(118) },
    { id: 3, logo: "img/logos/sehzadeler.png", name: "Şehzadeler Belediyesi", short: "ŞZB", description: "Temizlik işleri, park-bahçeler, kaldırım ve çevre düzeni.", email: "iletisim@sehzadeler.urbanissue.io", phone: "0236 000 00 03", tone: "violet", active: true, createdAt: ago(118) },
    { id: 4, logo: "img/logos/maski.png", name: "MASKİ", short: "MSK", description: "İçme suyu, atık su ve kanalizasyon hatları.", email: "iletisim@maski.urbanissue.io", phone: "0236 000 00 04", tone: "blue", active: true, createdAt: ago(110) },
    { id: 5, logo: "img/logos/gdz.png", name: "GDZ Elektrik Dağıtım", short: "GDZ", description: "Sokak ve cadde aydınlatma arızaları.", email: "iletisim@gdz.urbanissue.io", phone: "0236 000 00 05", tone: "sun", active: true, createdAt: ago(100) },
    { id: 6, logo: "img/logos/kgm.png", name: "Karayolları Manisa Şube Şefliği", short: "KGM", description: "Devlet ve il yollarının bakım-onarımı, bu yollardaki trafik işaretleri.", email: "iletisim@kgm.urbanissue.io", phone: "0236 000 00 06", tone: "coral", active: true, createdAt: ago(60) }
  ];

  /* Routing rules (category + city + district? + road type? → institution)
     districtId null = whole city · roadClass null = all road types ("state" state road, "main" main street, "local" local street) */
  let rid = 1;
  const rules = [];
  const addRule = (cat, dist, inst, d, rc) => rules.push({ id: rid++, categoryId: cat, cityId: 45, districtId: dist, roadClass: rc || null, institutionId: inst, createdAt: ago(d) });
  [3, 8].forEach(c => addRule(c, null, 1, 115));
  [3, 8].forEach(c => addRule(c, null, 6, 58, "state"));   // state road → KGM (Highways)
  addRule(3, 17, 2, 57, "local");                          // pothole on a local street → district municipality
  addRule(3, 15, 3, 57, "local");
  addRule(4, null, 1, 56, "main");                         // main-street sidewalk → metropolitan municipality
  [1, 4, 7, 2].forEach(c => addRule(c, 17, 2, 112));
  [1, 4, 7, 2].forEach(c => addRule(c, 15, 3, 112));
  addRule(5, null, 4, 108);
  addRule(6, null, 5, 98);

  const users = [
    { id: "c1", role: "Citizen", name: "Elif Yılmaz", email: "elif@example.com", phone: "0532 000 11 22", lang: "tr", active: true, createdAt: ago(60) },
    { id: "c2", role: "Citizen", name: "Mert Kaya", email: "mert@example.com", phone: "0533 000 33 44", lang: "tr", active: true, createdAt: ago(52) },
    { id: "c3", role: "Citizen", name: "Zeynep Arslan", email: "zeynep@example.com", phone: "", lang: "tr", active: true, createdAt: ago(40) },
    { id: "c4", role: "Citizen", name: "Can Öztürk", email: "can@example.com", phone: "0535 000 55 66", lang: "en", active: true, createdAt: ago(33) },
    { id: "u1", role: "InstitutionUser", institutionId: 1, name: "Ahmet Demir", email: "ahmet@mbb.urbanissue.io", phone: "", lang: "tr", active: true, createdAt: ago(115) },
    { id: "u2", role: "InstitutionUser", institutionId: 2, name: "Selin Aydın", email: "selin@yunusemre.urbanissue.io", phone: "", lang: "tr", active: true, createdAt: ago(112) },
    { id: "u3", role: "InstitutionUser", institutionId: 3, name: "Burak Çelik", email: "burak@sehzadeler.urbanissue.io", phone: "", lang: "tr", active: true, createdAt: ago(112) },
    { id: "u4", role: "InstitutionUser", institutionId: 4, name: "Hakan Şahin", email: "hakan@maski.urbanissue.io", phone: "", lang: "tr", active: true, createdAt: ago(108) },
    { id: "u5", role: "InstitutionUser", institutionId: 5, name: "Deniz Kurt", email: "deniz@gdz.urbanissue.io", phone: "", lang: "tr", active: true, createdAt: ago(98) },
    { id: "u6", role: "InstitutionUser", institutionId: 6, name: "Murat Yıldız", email: "murat@kgm.urbanissue.io", phone: "", lang: "tr", active: true, createdAt: ago(58) },
    { id: "a1", role: "SuperAdmin", name: "Sistem Yöneticisi", email: "admin@urbanissue.io", phone: "", lang: "tr", active: true, createdAt: ago(125) }
  ];

  /* Incidents. flow: [type, days ago, note?, from?, to?]
     type: Created | UnderReview | InProgress | Solved | Rejected | Transferred */
  const raw = [
    { id: 1031, pv: 0, rc: "main", c: "c1", cat: 3, inst: 1, d: 15, lat: 38.6152, lng: 27.4371, addr: "Mustafa Kemal Paşa Cd. No: 112, Kuşlubahçe Mah., Şehzadeler / Manisa", pub: true,
      desc: "Mustafa Kemal Paşa Caddesi'nde otobüs durağının hemen önünde derin bir çukur var. Yağmurdan sonra su doluyor, araçlar ani fren yapıyor.",
      flow: [["Created", 14.6], ["UnderReview", 14.2], ["InProgress", 12, "Asfalt ekibimiz yönlendirildi; çalışma bu hafta içinde planlandı."], ["Solved", 9, "Çukur sıcak asfalt ile kapatıldı. Bildiriminiz için teşekkür ederiz."]], after: true, rating: null, sup: 23 },
    { id: 1032, c: "c2", cat: 1, inst: 2, d: 6, lat: 38.6248, lng: 27.3884, addr: "Laleli Mah. 5615 Sk. No: 4, Yunusemre / Manisa", pub: true,
      desc: "Konteynerler üç gündür boşaltılmadı, çöpler kaldırıma taşmış durumda. Çevrede kötü koku var.",
      flow: [["Created", 5.8], ["UnderReview", 5.2], ["InProgress", 4.6, "Bölgeye ek araç planlandı."]], sup: 17 },
    { id: 1033, c: "c1", cat: 6, inst: 5, d: 4, lat: 38.6118, lng: 27.4255, addr: "Atatürk Blv. No: 48, Tevfikiye Mah., Şehzadeler / Manisa", pub: true,
      desc: "Atatürk Bulvarı'nda arka arkaya üç sokak lambası yanmıyor. Akşam saatlerinde yol çok karanlık kalıyor.",
      flow: [["Created", 3.9], ["UnderReview", 3.1]], sup: 9 },
    { id: 1034, c: "c1", cat: 5, inst: 4, d: 0.3, lat: 38.6205, lng: 27.4010, addr: "Muradiye Mah. 2810 Sk. No: 9, Yunusemre / Manisa", pub: true,
      desc: "Rögar kapağının etrafından sürekli temiz su sızıyor; kaldırım ve yolun bir kısmı ıslak.",
      flow: [["Created", 0.3]], sup: 2 },
    { id: 1035, c: "c2", cat: 7, inst: 3, d: 22, lat: 38.6189, lng: 27.4502, addr: "Alay Mah. Şehitler Parkı, Şehzadeler / Manisa", pub: true,
      desc: "Parktaki çocuk salıncağının zinciri kopmuş, oturak yerde duruyor. Çocuklar için tehlikeli.",
      flow: [["Created", 21.8], ["UnderReview", 21], ["InProgress", 19, "Park ve Bahçeler ekibine iş emri açıldı."], ["Solved", 16, "Salıncak zinciri ve oturağı yenilendi."]], after: true, rating: 4, fb: "Hızlı ilgilendiğiniz için teşekkürler.", sup: 31 },
    { id: 1036, c: "c3", cat: 2, inst: 2, d: 11, lat: 38.6272, lng: 27.3958, addr: "Güzelyurt Mah. 6410 Sk. No: 2, Yunusemre / Manisa", pub: true,
      desc: "Apartman bahçe duvarına sprey boyayla yazılar yazılmış.",
      flow: [["Created", 10.8], ["UnderReview", 10.1], ["Rejected", 9.5, "Duvar özel mülke ait olduğu için temizlik site yönetimince yapılmalıdır."]], sup: 4 },
    { id: 1037, c: "c1", cat: 4, inst: 2, d: 9, lat: 38.6163, lng: 27.4161, addr: "Akmescit Mah. 1580 Sk. No: 7, Yunusemre / Manisa", pub: true,
      desc: "Kaldırım taşları kalkmış, yaşlılar ve bebek arabalarıyla geçmek çok zor.",
      flow: [["Created", 8.8, null, null, 3], ["UnderReview", 8.4], ["Transferred", 8.1, "Adres Yunusemre ilçe sınırları içinde kalıyor; ilgili belediyeye aktarıldı.", 3, 2], ["UnderReview", 7.6], ["InProgress", 6, "Kaldırım yenileme programına alındı."]], sup: 12 },
    { id: 1038, via: "default", c: "c2", cat: 9, inst: 1, d: 2, lat: 38.6098, lng: 27.4440, addr: "Nişancıpaşa Mah. 1203 Sk., Şehzadeler / Manisa", pub: true,
      desc: "Plakasız beyaz bir araç iki aydır aynı yerde duruyor, lastikleri inmiş.",
      flow: [["Created", 1.9]], sup: 6 },
    { id: 1039, c: "c1", cat: 10, inst: null, d: 1, lat: 38.6231, lng: 27.4083, addr: "Uncubozköy Mah. 5520 Sk., Yunusemre / Manisa", pub: false,
      desc: "Gece 02:00'den sonra inşaat alanında jeneratör çalıştırılıyor, uyumak mümkün değil.",
      flow: [["Created", 0.9]], sup: 0 },
    { id: 1040, rc: "main", c: "c3", cat: 8, inst: 1, d: 7, lat: 38.6129, lng: 27.4337, addr: "Mustafa Kemal Paşa Cd. / Cumhuriyet Kavşağı, Şehzadeler / Manisa", pub: true,
      desc: "Kavşaktaki yaya trafik lambası sürekli kırmızı yanıyor, yayalar kırmızıda geçmek zorunda kalıyor.",
      flow: [["Created", 6.9], ["UnderReview", 6.5], ["InProgress", 5, "Sinyalizasyon ekibi arıza kaydını aldı; kontrol ünitesi değişecek."]], sup: 19 },
    { id: 1041, c: "c4", cat: 1, inst: 3, d: 0.6, lat: 38.6178, lng: 27.4475, addr: "Utku Mah. 3104 Sk. No: 15, Şehzadeler / Manisa", pub: true,
      desc: "Sokağın başına moloz ve eski mobilya bırakılmış, geçişi engelliyor.",
      flow: [["Created", 0.6]], sup: 3 },
    { id: 1042, rc: "main", c: "c1", cat: 3, inst: 1, d: 5, lat: 38.6196, lng: 27.4091, addr: "Yarhasanlar Cd. No: 31, Yunusemre / Manisa", pub: true,
      desc: "Okul girişinin karşısındaki yolda geniş bir çökme var. Öğrenci servisleri manevra yaparken zorlanıyor.",
      flow: [["Created", 4.9], ["UnderReview", 4.6], ["InProgress", 3.2, "Zemin etüdü yapıldı, yama çalışması planlandı."]], sup: 27,
      msgs: [["inst", 4.5, "Merhaba, talebiniz ekiplerimize iletildi. Çökmenin yaklaşık genişliğini paylaşabilir misiniz?"], ["citizen", 4.3, "Yaklaşık 1,5 metre genişliğinde. Dün akşam bir araç tekeri girdi, gittikçe büyüyor."], ["inst", 3.2, "Teşekkürler. Bölgeye uyarı dubası konuldu, asfalt yaması bu hafta yapılacak."]] },
    { id: 1043, c: "c2", cat: 5, inst: 4, d: 18, lat: 38.6107, lng: 27.4392, addr: "Dilşikar Mah. 1508 Sk., Şehzadeler / Manisa", pub: true,
      desc: "Yağmur suyu ızgarası tıkalı; her yağışta sokak göle dönüyor.",
      flow: [["Created", 17.9], ["UnderReview", 17], ["InProgress", 15], ["Solved", 13, "Izgara ve bağlantı hattı temizlendi."]], after: true, rating: 5, sup: 14 },
    { id: 1044, c: "c3", cat: 6, inst: 5, d: 26, lat: 38.6259, lng: 27.4027, addr: "Keçiliköy Mah. 5701 Sk., Yunusemre / Manisa", pub: true,
      desc: "Parkın içindeki aydınlatma direklerinin hiçbiri yanmıyor.",
      flow: [["Created", 25.8], ["UnderReview", 25], ["Solved", 21, "Armatürler değiştirildi."]], after: true, rating: 5, sup: 22 },
    { id: 1045, c: "c4", cat: 1, inst: null, d: 3, lat: 38.4980, lng: 27.7055, addr: "Selvilitepe Mah., Turgutlu / Manisa", pub: true,
      desc: "Pazar yeri sonrası atıklar toplanmamış.",
      flow: [["Created", 2.9]], sup: 5 },
    { id: 1046, c: "c1", cat: 7, inst: 2, d: 2.5, lat: 38.6215, lng: 27.3922, addr: "Laleli Mah. Gençlik Parkı, Yunusemre / Manisa", pub: false,
      desc: "Parktaki bankların ikisi kırık, çiviler dışarıda.",
      flow: [["Created", 2.4], ["UnderReview", 1.8]], sup: 0 },
    { id: 1047, via: "default", c: "c2", cat: 11, inst: 3, d: 8, lat: 38.6141, lng: 27.4518, addr: "Ağaçlı Mah. 4201 Sk., Şehzadeler / Manisa", pub: true,
      desc: "Sokak adı tabelası düşmüş, adres bulmak zorlaşıyor.",
      flow: [["Created", 7.9, null, null, 1], ["UnderReview", 7.5], ["Transferred", 7.2, "Sokak tabelaları ilçe belediyesinin sorumluluğunda; ilgili belediyeye aktarıldı.", 1, 3], ["UnderReview", 6.8], ["InProgress", 5.5, "Tabela yeniden üretime gönderildi."]], sup: 2 },
    { id: 1048, c: "c4", cat: 4, inst: null, d: 4, lat: 38.4851, lng: 28.1402, addr: "Cumhuriyet Mah., Salihli / Manisa", pub: true,
      desc: "Kaldırım rampası çok dik, tekerlekli sandalyeyle kullanılamıyor.",
      flow: [["Created", 3.8]], sup: 8 },
    { id: 1049, c: "c3", cat: 7, inst: 2, d: 1.2, lat: 38.6187, lng: 27.3847, addr: "Muradiye Mah. Çınarlı Park, Yunusemre / Manisa", pub: true,
      desc: "Parkın sulama sistemi patlamış, çimler çamur oldu.",
      flow: [["Created", 1.1]], sup: 4 },
    { id: 1050, rc: "main", c: "c2", cat: 3, inst: 1, d: 0.15, lat: 38.6093, lng: 27.4296, addr: "Karaağaçlı Mah. Fatih Cd. No: 21, Şehzadeler / Manisa", pub: true,
      desc: "Doğalgaz kazısından sonra yol düzgün kapatılmamış, araçlar sekiyor.",
      flow: [["Created", 0.15]], sup: 1 },
    { id: 1051, rc: "main", c: "c4", cat: 8, inst: 1, d: 30, lat: 38.6235, lng: 27.4150, addr: "Yunusemre Kavşağı, Yunusemre / Manisa", pub: true,
      desc: "Dur levhası devrilmiş, kavşakta öncelik karışıyor.",
      flow: [["Created", 29.8], ["UnderReview", 29.5], ["InProgress", 28.8], ["Solved", 27.5, "Levha yeniden dikildi."]], after: true, rating: 5, sup: 11 },
    { id: 1052, rc: "main", c: "c3", cat: 3, inst: 1, d: 2.2, lat: 38.6171, lng: 27.4002, addr: "Gaybi Cd. No: 8, Yunusemre / Manisa", pub: true,
      desc: "Yolda tümsekleşme var, motosiklet sürücüleri için tehlikeli.",
      flow: [["Created", 2.1], ["UnderReview", 1.4]], sup: 7 },
    { id: 1053, rc: "state", c: "c4", cat: 3, inst: 6, d: 3.5, lat: 38.6009, lng: 27.4822, addr: "Devlet Yolu (Turgutlu yönü), Karaköy Mah., Şehzadeler / Manisa", pub: true,
      desc: "Turgutlu yönündeki devlet yolunda, kavşak çıkışında derin bir çukur var; araçlar şerit değiştirerek kaçıyor.",
      flow: [["Created", 3.4], ["UnderReview", 3], ["InProgress", 1.5, "Yama ekibimiz programa aldı; çalışma gece saatlerinde yapılacak."]], sup: 15 }
  ];

  const statusFlowTypes = ["UnderReview", "InProgress", "Solved", "Rejected"];
  const instUser = { 1: "u1", 2: "u2", 3: "u3", 4: "u4", 5: "u5", 6: "u6" };
  const distOf = addr => districts.find(x => addr.includes(x.name + " /"))?.id || 15;

  const incidents = raw.map(r => {
    let status = "New";
    let curInst = null;
    const history = [];
    let solvedAt = null;
    r.flow.forEach(f => {
      const [type, d, note, from, to, by] = f;
      const at = ago(d);
      if (type === "Created") {
        curInst = (to !== undefined) ? to : r.inst;
        history.push({ type: "Created", at, userId: r.c, note: null });
      } else if (type === "Transferred") {
        history.push({ type: "Transferred", at, from: from, to: to, note, userId: by || instUser[from] || "a1", oldStatus: status, newStatus: "New" });
        curInst = to; status = "New";
      } else if (statusFlowTypes.includes(type)) {
        history.push({ type: "StatusChanged", at, oldStatus: status, newStatus: type, note: note || null, userId: instUser[curInst] || "a1" });
        status = type;
        if (type === "Solved") solvedAt = at;
      }
    });
    const photos = [{ type: "Before", ph: r.cat, v: r.pv !== undefined ? r.pv : r.id % 3, inc: r.id }];
    if (r.id % 2 === 0) photos.push({ type: "Before", ph: r.cat, v: (r.id + 1) % 3 });
    if (r.after) photos.push({ type: "After", ph: r.cat, v: 0, inc: r.id });
    return {
      id: r.id, citizenId: r.c, categoryId: r.cat, institutionId: r.inst, description: r.desc,
      lat: r.lat, lng: r.lng, address: r.addr, cityId: 45, districtId: distOf(r.addr), roadClass: r.rc || "local", isPublic: r.pub,
      routedVia: r.via || (history[0] && (r.flow[0][4] !== undefined ? r.flow[0][4] : r.inst) ? "rule" : null),
      status, createdAt: ago(r.d), updatedAt: history[history.length - 1].at, solvedAt,
      rating: r.rating ?? null, feedback: r.fb || null, feedbackAt: r.rating ? ago(r.d - 7) : null,
      photos, history,
      messages: (r.msgs || []).map((m, i) => ({ id: r.id * 10 + i, fromInst: m[0] === "inst", senderId: m[0] === "inst" ? instUser[r.inst] : r.c, body: m[2], at: ago(m[1]) })),
      comments: [], supporters: [], supportBase: r.sup || 0
    };
  });

  // Comments (public incidents)
  const addComment = (iid, uid, d, body) => {
    const inc = incidents.find(i => i.id === iid);
    inc.comments.push({ id: iid * 100 + inc.comments.length, userId: uid, body, at: ago(d) });
  };
  addComment(1031, "c3", 13, "Ben de her gün bu duraktan biniyorum, gerçekten tehlikeliydi.");
  addComment(1031, "c4", 8.5, "Bugün geçtim, düzgün kapatılmış. Eline sağlık!");
  addComment(1042, "c2", 4, "Çocuğumun okulu burada, sabahları servisler çok zorlanıyor.");
  addComment(1042, "c3", 3.5, "Destekliyorum, akşam saatlerinde görünmüyor bile.");
  addComment(1032, "c1", 5, "Aynı sokakta oturuyorum, koku gerçekten dayanılmaz.");
  addComment(1035, "c1", 17, "Teşekkürler, çocuklar yeniden kullanabiliyor.");
  addComment(1040, "c2", 6, "Dün akşam da aynıydı.");
  addComment(1033, "c2", 3, "Ben de fark ettim, özellikle köşe çok karanlık.");

  // Supports (real users)
  [[1031, "c3"], [1031, "c4"], [1042, "c2"], [1042, "c3"], [1032, "c1"], [1040, "c1"], [1035, "c1"], [1033, "c2"]].forEach(([iid, uid]) => incidents.find(i => i.id === iid).supporters.push(uid));

  let nid = 1;
  const notifications = [];
  const n = (userId, type, incidentId, d, read) => notifications.push({ id: nid++, userId, type, incidentId, isRead: !!read, at: ago(d) });
  n("c1", "StatusChanged", 1031, 9, false);
  n("c1", "NewMessage", 1042, 3.2, false);
  n("c1", "StatusChanged", 1042, 3.2, false);
  n("c1", "NewComment", 1033, 3, true);
  n("c1", "StatusChanged", 1033, 3.1, true);
  n("c1", "Transferred", 1037, 8.1, true);
  n("c1", "StatusChanged", 1037, 6, true);
  n("c1", "StatusChanged", 1046, 1.8, true);
  n("u1", "IncidentAssigned", 1050, 0.15, false);
  n("u1", "NewMessage", 1042, 4.3, true);
  n("u1", "IncidentAssigned", 1052, 2.1, true);
  n("u2", "IncidentAssigned", 1049, 1.1, false);
  n("u2", "Transferred", 1037, 8.1, true);
  n("u3", "IncidentAssigned", 1041, 0.6, false);
  n("u4", "IncidentAssigned", 1034, 0.3, false);
  n("u1", "IncidentAssigned", 1038, 1.9, false);
  n("u6", "IncidentAssigned", 1053, 3.4, true);
  n("a1", "IncidentAssigned", 1039, 0.9, false);
  n("a1", "IncidentAssigned", 1045, 2.9, true);
  n("a1", "IncidentAssigned", 1048, 3.8, true);

  const contactMessages = [
    { id: 1, name: "Ayşe Koç", email: "ayse@example.com", subject: "Kurum olarak katılmak istiyoruz", body: "Merhaba, ilçemizdeki muhtarlık olarak platforma nasıl dahil olabileceğimizi öğrenmek istiyoruz.", isRead: false, at: ago(1.3) },
    { id: 2, name: "Okan Er", email: "okan@example.com", subject: "Uygulama önerisi", body: "Sorunları harita üzerinde ilçe bazında filtreleyebilmek çok iyi olur. Ellerinize sağlık.", isRead: false, at: ago(2.7) },
    { id: 3, name: "Nur Tekin", email: "nur@example.com", subject: "Şifremi unuttum", body: "Hesabıma giriş yapamıyorum, şifremi sıfırlayabilir misiniz?", isRead: true, at: ago(6) }
  ];

  window.UI_SEED = { categories, cities, districts, institutions, rules, users, incidents, notifications, contactMessages, nextIds: { incident: 1054, rule: rid, notification: nid, user: 1, contact: 4, institution: 7, category: 12 } };
})();
