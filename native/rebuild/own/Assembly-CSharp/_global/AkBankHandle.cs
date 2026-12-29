// Port's own record of a loaded sound bank; the cookie of a bank load callback.
public class AkBankHandle
{
    public uint m_BankID;
    public string bankName;
    public int RefCount;

    public AkBankHandle(string name)
    {
        bankName = name;
    }
}
