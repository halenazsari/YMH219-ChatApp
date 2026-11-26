# YMH219 - İstemci-Sunucu Chat Uygulaması

Nesne Tabanlı Programlama (YMH 219) dersi ek uygulama ödevi. `TcpListener` / `TcpClient` ile
geliştirilmiş, Windows Forms arayüzlü bir sohbet sistemidir. Bir sunucu uygulaması ve buna
bağlanan bir veya daha fazla istemci uygulamasından oluşur. Aynı bilgisayarda veya aynı yerel
ağda çalışır.

## Kullanılan Teknolojiler

- C# / .NET 8, Windows Forms
- `System.Net.Sockets` (`TcpListener`, `TcpClient`, `NetworkStream`)
- `StreamReader` / `StreamWriter`: her mesaj tek satırlık JSON olarak gönderilir
- `System.Text.Json` (mesajların serileştirilmesi)
- `async` / `await`, `CancellationToken`, `SemaphoreSlim`
- Harici NuGet paketi kullanılmamıştır.

## Proje Yapısı

```
ChatApp.sln
├── ChatApp.Shared/              Sunucu ve istemcinin ortak kullandığı sınıf kütüphanesi
│   ├── ChatMessage.cs           Mesaj modeli, JSON dönüşümü, ekran formatı
│   ├── MessageType.cs           Join, Chat, Private, System, UserList, Leave ...
│   └── Protocol.cs              Varsayılan port, kullanıcı adı doğrulama
├── ChatServer/                  Sunucu (WinForms)
│   ├── ServerForm.cs            Başlat/Durdur, bağlı istemciler, günlük
│   └── Network/
│       ├── ChatServerEngine.cs  Bağlantı kabulü, mesaj dağıtımı, istemci listesi
│       └── ClientConnection.cs  Tek bir istemcinin bağlantısı ve bilgileri
└── ChatClient/                  İstemci (WinForms)
    ├── ClientForm.cs            Bağlan, mesaj gönder, bağlantıyı kes, kullanıcı listesi
    ├── Network/
    │   └── ChatClientConnection.cs  Sunucu bağlantısı ve arka planda mesaj dinleme
    └── Services/
        └── ChatHistory.cs       Mesaj geçmişini dosyaya kaydetme
```

## Kurulum ve Çalıştırma

1. Depoyu klonlayın:
   ```bash
   git clone https://github.com/halenazsari/YMH219-ChatApp.git
   ```
2. `ChatApp.sln` dosyasını Visual Studio 2022 ile açın.
3. Solution'a sağ tıklayın, **Configure Startup Projects** → **Multiple startup projects** seçin
   ve `ChatServer` ile `ChatClient` projelerini **Start** yapın. Ardından `F5` ile çalıştırın.
4. Sunucu penceresinde **Sunucuyu Başlat** butonuna basın (varsayılan port 5000).
5. İstemci penceresinde kullanıcı adı yazıp **Bağlan** butonuna basın.
   Birden fazla istemci denemek için `ChatClient.exe` dosyasını (`ChatClient\bin\Debug\net8.0-windows\`) birkaç kez açabilirsiniz.

Komut satırından (Windows, iki ayrı terminalde):

```bash
dotnet run --project ChatServer
```

```bash
dotnet run --project ChatClient
```

Farklı bilgisayardan bağlanmak için istemcide sunucu bilgisayarın yerel IP adresini (ör. `192.168.1.20`)
yazın. Windows Güvenlik Duvarı ilk çalıştırmada izin isteyebilir.

## Temel Özellikler

**Sunucu**
- Port seçimi, **Başlat / Durdur**, çalışma durumu göstergesi
- Bağlı istemcilerin listesi: kullanıcı adı, IP:port ve bağlanma saati
- Bağlanma, ayrılma ve mesaj olaylarının zaman bilgili günlüğü
- Aynı kullanıcı adının ikinci kez kullanılması engellenir

**İstemci**
- Sunucu adresi, port ve kullanıcı adı ile **Bağlan**
- **Gönder** (veya Enter) ile mesaj gönderme, **Bağlantıyı Kes**
- Gönderilen ve alınan mesajlar zaman bilgisiyle ve renkli gösterilir
- Çevrimiçi kullanıcılar listesi
- Sunucuya ulaşılamaması, zaman aşımı veya bağlantının kopması uygulamayı kapatmaz, kullanıcıya mesajla bildirilir

**İsteğe bağlı geliştirmeler**
- Birden fazla istemci aynı odada sohbet edebilir
- **Özel mesaj:** alıcı kutusundan kullanıcı seçilerek (veya listede çift tıklanarak)
- **Geçmişi Kaydet:** mesaj geçmişi `.txt` dosyasına kaydedilir

## Mesaj Protokolü

Her mesaj, `StreamWriter.WriteLine` ile tek satır JSON olarak yazılır ve karşı tarafta `ReadLineAsync` ile okunur:

```json
{"Type":"Chat","Sender":"ali","Target":null,"Text":"Merhaba","Users":null,"Timestamp":"2026-11-26T15:30:12"}
```

1. İstemci bağlanınca `Join` gönderir; sunucu `JoinAccepted` veya `JoinRejected` ile yanıt verir.
2. Sunucu her katılma/ayrılmada herkese `System` ve güncel `UserList` mesajı yollar.
3. `Chat` mesajları herkese, `Private` mesajları yalnızca hedefe ve gönderene iletilir.
4. İstemci ayrılırken `Leave` gönderir.

## Ekran Görüntüleri

| Sunucu | İstemci |
| --- | --- |
| ![Sunucu](docs/screenshots/server.png) | ![İstemci](docs/screenshots/client.png) |

## Bilinen Sınırlamalar / Geliştirme Notları

- Mesajlar şifrelenmeden gönderilir; yalnızca yerel ağda ders amaçlı kullanım içindir.
- Tek bir ortak oda vardır; birden fazla oda desteği yoktur.
- Mesaj geçmişi yalnızca istemci tarafında, kullanıcı isterse kaydedilir.

## Öğrenci

- **Ad Soyad:** Halenaz Sarı
- **Öğrenci No:** _(buraya öğrenci numaranızı yazın)_
