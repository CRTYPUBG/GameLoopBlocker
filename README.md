# GameLoop Güncelleme Engelleyici

<img width="150" alt="GameLoop Güncelleme Engelleyici" src="logo.png">
https://www.virustotal.com/gui/file/3ec38fb50b869ecc0b70f9c5acd99e6755c83533bb492e484547178f6a20b80a?nocache=1

**By CRTY & RAMBO** · [CRTY DEV](https://crty-dev.com)

GameLoop'un sessiz güncellemesini tek tıkla engeller, eski ve stabil sürümü korur. Gerekirse tek tıkla geri alır, gerekirse GameLoop'u kalıntısız siler.

---

## Neden?

GameLoop 7.x (64-bit) sürümü, kullanıcıya sormadan arka planda kendini günceller. Eski 32-bit GameLoop (AppMarket) sürümünü kullanan birçok oyuncu için bu, FPS düşüşü, donma ve uyumsuzluk demek.
Bu program yeni sürümün kurulmasını ve çalışmasını engeller; eski sürüme dokunmaz.

---

## Özellikler

- **Güncellemeyi Engelle**
  - GameLoop süreçlerini kapatır
  - Yeni sürümün 15 çalıştırılabilir dosyasını Windows seviyesinde engeller (Image File Execution Options)
  - Yeni sürümün `GameLoopService` servisini kaldırır
  - Yeni sürümün kurulum klasörlerini (`Program Files\Tencent\GameLoop`, `GameAssist`) yazmaya kapatır
  - Eski sürümün kendi güncelleyicisini (`TUpdate.exe`) devre dışı bırakır ve güvenlik duvarında internet erişimini keser
- **Geri Al**
  - Yukarıdaki tüm değişiklikleri geri alır, GameLoop yeniden normal şekilde güncellenebilir
- **Tam Sil**
  - GameLoop / Tencent süreçlerini, servislerini, sürücülerini (driver store dahil), registry kayıtlarını ve klasörlerini siler
  - GPU shader önbelleğini ve geçici dosyaları temizler
  - **İşlem sonunda her şeyi yeniden kontrol eder** ve geriye kalıntı varsa tek tek listeler
  - Güncelleme engellerini de otomatik kaldırır, böylece temiz kurulum sorunsuz çalışır
- **Durum göstergesi:** program açıldığında engelin aktif olup olmadığını gösterir

---

## İndirme ve Kullanım

1. [**Releases**](https://github.com/CRTYPUBG/GameLoopBlocker/releases/latest) sayfasından `GameLoopBlocker.exe` dosyasını indir.
2. Çift tıkla. Windows yönetici izni isteyecek, onayla.
3. İstediğin butona bas:

| Buton | Ne yapar |
|---|---|
| **Güncellemeyi Engelle** | Güncellemeyi engeller |
| **Geri Al** | Engelleri kaldırır |
| **Tam Sil** | GameLoop'u kalıntısız siler (onay sorar) |

Kurulum gerekmez. Tek exe, ek bir şey yüklemen gerekmez (Windows 10/11'de .NET Framework 4.8 hazır gelir).

> [!WARNING]
> Bazı antivirüsler registry, servis ve sürücü işlemleri yaptığı için programı yanlışlıkla zararlı olarak işaretleyebilir (false positive). Kaynak kodu açık, istersen kendin derleyebilirsin. Emin değilsen önce sanal makinede dene.

> [!NOTE]
> **Tam Sil**, `HKLM\SOFTWARE\Tencent` anahtarını komple sildiği için Tencent'in diğer programlarının kayıtları da gider. İşlemden sonra bilgisayarı yeniden başlat.

---

## Güncellemeler

Program ve tüm güncellemeler **yalnızca bu GitHub deposundan** dağıtılır.

- En yeni sürüm: [Releases](https://github.com/CRTYPUBG/GameLoopBlocker/releases/latest)
- Değişiklikler: [Commits](https://github.com/CRTYPUBG/GameLoopBlocker/commits/main)
- Başka bir siteden veya kanaldan indirdiğin kopyalara güvenme.

GameLoop yeni bir güncelleme yöntemi veya yeni dosya adları getirirse bu depo güncellenir.

> [!TIP]
> **Sorun veya eksik mi buldun?**
> Bir [issue](https://github.com/CRTYPUBG/GameLoopBlocker/issues) aç: Windows sürümünü, GameLoop sürümünü ve programın log kutusundaki çıktıyı ekle.

---

## Kendin Derle

[.NET SDK](https://dotnet.microsoft.com/download) gerekir.

```
git clone https://github.com/CRTYPUBG/GameLoopBlocker.git
cd GameLoopBlocker
dotnet build -c Release
```

Çıktı: `bin\Release\net48\GameLoopBlocker.exe`

Yeni sürüm yayınlamak için (otomatik derlenir ve Releases'e yüklenir):

```
git tag v2.0.1
git push origin v2.0.1
```

---

## Eski Yöntem (PowerShell / .bat)

v1'deki `Engelle.ps1`, `GeriAl.ps1` ve `.bat` dosyaları artık gerekmiyor, hepsinin işlevi bu programda var.

---

**By CRTY & RAMBO** · [CRTY DEV](https://crty-dev.com) · info@crty-dev.com
