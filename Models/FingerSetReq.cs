namespace FaceBridge.Models
{
    public record FingerSetReq(string cardNo, int readerNo, int fingerId, string templateBase64);
}
