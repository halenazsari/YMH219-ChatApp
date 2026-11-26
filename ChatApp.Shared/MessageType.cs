namespace ChatApp.Shared;

/// <summary>İstemci ile sunucu arasında gönderilen mesaj türleri.</summary>
public enum MessageType
{
    /// <summary>İstemci → Sunucu: kullanıcı adıyla katılma isteği.</summary>
    Join,
    /// <summary>Sunucu → İstemci: katılma kabul edildi.</summary>
    JoinAccepted,
    /// <summary>Sunucu → İstemci: katılma reddedildi (ör. kullanıcı adı kullanımda).</summary>
    JoinRejected,
    /// <summary>Odadaki herkese giden sohbet mesajı.</summary>
    Chat,
    /// <summary>Yalnızca hedef kullanıcıya giden özel mesaj.</summary>
    Private,
    /// <summary>Sunucunun bilgilendirme mesajı (katıldı/ayrıldı/hata).</summary>
    System,
    /// <summary>Sunucu → İstemci: bağlı kullanıcıların güncel listesi.</summary>
    UserList,
    /// <summary>İstemci → Sunucu: bağlantıyı kapatma bildirimi.</summary>
    Leave
}
