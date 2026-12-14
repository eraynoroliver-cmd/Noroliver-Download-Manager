# Noroliver Download Manager (NDM)

Windows 11 x64 için Türkçe indirme yöneticisi. HTTP ve HTTPS indirmelerini parçalara böler, indirmeleri zamanlar ve Chrome ile çalışır. BitTorrent v1 ve magnet desteği için aria2 kullanır.

## Kurulum

1. GitHub Releases bölümünden NDM-2.0-Windows.zip dosyasını indirin.
2. ZIP dosyasının tamamını kalıcı bir klasöre çıkarın.
3. NDM.exe dosyasını çalıştırın. Chrome ve engine klasörlerini aynı yerde tutun.

## Chrome

NDM içinde Chrome düğmesine basın. Chrome'da chrome://extensions sayfasını açın, geliştirici modunu etkinleştirin ve “Paketlenmemiş öğe yükle” ile Chrome klasörünü seçin. Araç çubuğundaki NDM simgesi otomatik aktarımı açıp kapatır.

Desteklenen indirmelerin adresi ve boyutu yerel NDM uygulamasına aktarılır. Çerezler aktarılmaz. Oturum gerektiren adresler, gizli sekmeler ve blob bağlantıları otomatik aktarıma uygun olmayabilir. Aktarım başarılı olduğunda Chrome kendi indirmesini iptal eder. NDM penceresi arkada kalabilir.

## Derleme

Windows x64 üzerinde .NET Framework 4.8 ve PowerShell ile proje klasöründe aşağıdaki komutu çalıştırın.

~~~powershell
.\build.ps1
~~~

Derleme NDM.exe ve NDMHost.exe dosyalarını üretir. Torrent desteği için [aria2 1.37.0 Windows x64 paketinin](https://github.com/aria2/aria2/releases/tag/release-1.37.0) içeriğini engine klasörüne çıkarın. Çalıştırılabilir dosya engine/aria2c.exe konumunda olmalıdır.

## Üçüncü taraf yazılımı

aria2 ayrı bir işlem olarak çalışır. Kaynak arşivi aria2-1.37.0.tar.xz ve lisans metni aria2-LICENSE.txt olarak eklenmiştir. Torrent kullanımı sırasında IP adresiniz diğer eşlere görünür ve veri paylaşabilirsiniz.

Ayrıntılar için [kullanım kılavuzuna](Kullanim.txt) bakın.
