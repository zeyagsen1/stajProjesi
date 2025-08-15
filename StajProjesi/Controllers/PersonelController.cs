using StajProjesi.Models;



using System;
using System.Collections.Generic;
using System.Data.Entity.Validation;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Web;
using System.Web.Mvc;

namespace StajProjesi.Controllers
{

    public class PersonelController : Controller
    {
        IKProjectEntities1 db = new IKProjectEntities1();


        public ActionResult Index()
        {
            return View();
        }





        [HttpPost]
        public ActionResult SaveFile(HttpPostedFileBase file)
        {
            if (file != null && file.ContentLength > 0)
            {
                var fileName = Path.GetFileName(file.FileName);
                var path = Path.Combine(Server.MapPath("~/Uploads/"), fileName);

                // Ensure directory exists
                Directory.CreateDirectory(Server.MapPath("~/Uploads/"));

                file.SaveAs(path);

                // Return virtual path to preview or store
                string relativePath = Url.Content(Path.Combine("~/Uploads/", fileName));
                return Content(relativePath);
            }

            return new HttpStatusCodeResult(400, "No file uploaded");
        }



        [HttpPost]
        public JsonResult SavePersonel(Personeller personeller)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                             .SelectMany(v => v.Errors)
                             .Select(e => e.ErrorMessage).ToList();

                return Json(new { success = false, error = string.Join("; ", errors) });
            }
            try
            {
                using (var db = new IKProjectEntities1())
                {
                    var yeniPersonel = new Personeller
                    {
                        Ad = personeller.Ad,
                        Soyad = personeller.Soyad,
                        DogumTarihi = personeller.DogumTarihi,
                        MedeniDurum = personeller.MedeniDurum,
                        Adres = personeller.Adres,
                        Telefon = personeller.Telefon,
                        Email = personeller.Email,
                        Cinsiyet = personeller.Cinsiyet,
                        OkulBilgileri = new List<OkulBilgileri>(),
                        IsGecmisi = new List<IsGecmisi>(),
                        Dosyalar = new List<Dosyalar>()
                    };

                    if (personeller.OkulBilgileri != null)
                    {
                        foreach (var okul in personeller.OkulBilgileri)
                        {
                            yeniPersonel.OkulBilgileri.Add(new OkulBilgileri
                            {
                                OkulAdi = okul.OkulAdi,
                                BolumAdi = okul.BolumAdi,
                                MezuniyetYili = okul.MezuniyetYili
                            });
                        }
                    }

                    if (personeller.IsGecmisi != null)
                    {
                        foreach (var isg in personeller.IsGecmisi)
                        {
                            yeniPersonel.IsGecmisi.Add(new IsGecmisi
                            {
                                FirmaAdi = isg.FirmaAdi,
                                Pozisyon = isg.Pozisyon,
                                BaslangicTarihi = isg.BaslangicTarihi,
                                BitisTarihi = isg.BitisTarihi
                            });
                        }
                    }

                    if (personeller.Dosyalar != null && personeller.Dosyalar.Any())
                    {
                        foreach (var dosya in personeller.Dosyalar)
                        {
                            yeniPersonel.Dosyalar.Add(new Dosyalar
                            {
                                DosyaAdi = dosya.DosyaAdi,
                                DosyaTuru = dosya.DosyaTuru,
                                DosyaYolu = dosya.DosyaYolu,
                                YüklenmeTarihi = DateTime.Now
                            });
                        }
                    }

                    db.Personeller.Add(yeniPersonel);
                    db.SaveChanges();

                    return Json(new { success = true });
                }
            }
            catch (DbEntityValidationException ex)
            {
                var errorMessages = ex.EntityValidationErrors
                    .SelectMany(x => x.ValidationErrors)
                    .Select(x => x.ErrorMessage);
                var fullErrorMessage = string.Join("; ", errorMessages);
                return Json(new { success = false, error = fullErrorMessage });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }
        [HttpPost]
        public JsonResult UpdatePersonel(Personeller model)
        {
            try
            {
                var existing = db.Personeller
                                 .Include("OkulBilgileri")
                                 .Include("IsGecmisi")
                                 .Include("Dosyalar")
                                 .FirstOrDefault(p => p.PersonelId == model.PersonelId);

                if (existing == null)
                    return Json(new { success = false, error = "Personel bulunamadı." });

                // Temel bilgiler
                existing.Ad = model.Ad;
                existing.Soyad = model.Soyad;
                existing.DogumTarihi = model.DogumTarihi;
                existing.MedeniDurum = model.MedeniDurum;
                existing.Adres = model.Adres;
                existing.Telefon = model.Telefon;
                existing.Email = model.Email;
                existing.Cinsiyet = model.Cinsiyet;

                // Okul bilgileri sıfırlanıp yeniden ekleniyor
                db.OkulBilgileri.RemoveRange(existing.OkulBilgileri);
                if (model.OkulBilgileri != null)
                {
                    foreach (var okul in model.OkulBilgileri)
                    {
                        existing.OkulBilgileri.Add(new OkulBilgileri
                        {
                            OkulAdi = okul.OkulAdi,
                            BolumAdi = okul.BolumAdi,
                            MezuniyetYili = okul.MezuniyetYili
                        });
                    }
                }

                // İş geçmişi sıfırlanıp yeniden ekleniyor
                db.IsGecmisi.RemoveRange(existing.IsGecmisi);
                if (model.IsGecmisi != null)
                {
                    foreach (var isg in model.IsGecmisi)
                    {
                        existing.IsGecmisi.Add(new IsGecmisi
                        {
                            FirmaAdi = isg.FirmaAdi,
                            Pozisyon = isg.Pozisyon,
                            BaslangicTarihi = isg.BaslangicTarihi,
                            BitisTarihi = isg.BitisTarihi
                        });
                    }
                }

                // Dosyalar - önceki dosyalar ile güncellenen dosyalar karşılaştırılıyor
                var existingFiles = existing.Dosyalar.ToList();
                var updatedFilePaths = model.Dosyalar?.Select(d => d.DosyaYolu).ToList() ?? new List<string>();

                // Silinen dosyalar tespit edilip siliniyor
                var filesToDelete = existingFiles.Where(d => !updatedFilePaths.Contains(d.DosyaYolu)).ToList();
                foreach (var fileToDelete in filesToDelete)
                {
                    var physicalPath = Server.MapPath(fileToDelete.DosyaYolu);
                    db.Dosyalar.Remove(fileToDelete);

                    if (System.IO.File.Exists(physicalPath))
                    {
                        System.IO.File.Delete(physicalPath);
                    }
                }

                // Yeni dosyalar ekleniyor
                if (model.Dosyalar != null && model.Dosyalar.Any())
                {
                    foreach (var dosya in model.Dosyalar)
                    {
                        bool alreadyExists = existing.Dosyalar
                            .Any(d => d.DosyaYolu == dosya.DosyaYolu);

                        if (!alreadyExists && !string.IsNullOrWhiteSpace(dosya.DosyaYolu))
                        {
                            existing.Dosyalar.Add(new Dosyalar
                            {
                                DosyaAdi = dosya.DosyaAdi,
                                DosyaTuru = dosya.DosyaTuru,
                                DosyaYolu = dosya.DosyaYolu,
                                YüklenmeTarihi = DateTime.Now
                            });
                        }
                    }
                }

                db.SaveChanges();
                return Json(new { success = true });
            }
            catch (DbEntityValidationException ex)
            {
                var errorMessages = ex.EntityValidationErrors
                    .SelectMany(e => e.ValidationErrors)
                    .Select(e => $"{e.PropertyName}: {e.ErrorMessage}");
                var fullErrorMessage = string.Join("; ", errorMessages);
                return Json(new { success = false, error = fullErrorMessage });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }


        public ActionResult Liste(string sortBy = "Ad", string sortOrder = "asc")
        {
            var personeller = db.Personeller.AsQueryable();

            switch (sortBy.ToLower())
            {
                case "soyad":
                    personeller = sortOrder == "desc" ? personeller.OrderByDescending(p => p.Soyad) : personeller.OrderBy(p => p.Soyad);
                    break;
                case "dogumtarihi":
                    personeller = sortOrder == "desc" ? personeller.OrderByDescending(p => p.DogumTarihi) : personeller.OrderBy(p => p.DogumTarihi);
                    break;
                default:
                    personeller = sortOrder == "desc" ? personeller.OrderByDescending(p => p.Ad) : personeller.OrderBy(p => p.Ad);
                    break;
            }

            return View("Liste", personeller.ToList());
        }


        [HttpPost]
        public ActionResult Delete(int id)
        {
            var personel = db.Personeller.Find(id);
            if (personel != null)
            {
                db.OkulBilgileri.RemoveRange(personel.OkulBilgileri);
                db.IsGecmisi.RemoveRange(personel.IsGecmisi);
                db.Dosyalar.RemoveRange(personel.Dosyalar);
                db.Personeller.Remove(personel);
                db.SaveChanges();
            }
            return new EmptyResult();
        }

        public ActionResult Edit(int id)
        {
            var personel = db.Personeller
                            .Include("OkulBilgileri")
                            .Include("IsGecmisi")
                            .Include("Dosyalar")
                            .FirstOrDefault(p => p.PersonelId == id);

            if (personel == null)
            {
                return HttpNotFound();
            }
            ViewBag.dosya = personel.Dosyalar.FirstOrDefault();
            return View("Edit", personel); // Views/Personel/Edit.cshtml
        }




        [HttpPost]
        public JsonResult DeleteFile(int id)
        {
            try
            {
                var dosya = db.Dosyalar.Find(id);
                if (dosya != null)
                {
                    // Get physical path
                    var filePath = Server.MapPath(dosya.DosyaYolu);

                    // Remove from database
                    db.Dosyalar.Remove(dosya);
                    db.SaveChanges();

                    // Delete physical file
                    if (System.IO.File.Exists(filePath))
                    {
                        System.IO.File.Delete(filePath);
                    }

                    return Json(new { success = true, filePath = dosya.DosyaYolu });
                }
                return Json(new { success = false, error = "Dosya bulunamadı." });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, error = ex.Message });
            }
        }









    }
}