 namespace Models;

    public class WalletDto
    {
        public string Address { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public byte[] PrivateKey { get; set; } = Array.Empty<byte>();
        public byte[] PublicKey { get; set; } = Array.Empty<byte>();
    }

    public class WalletStateDto
    {
        public List<WalletDto> Wallets { get; set; } = new();
        public string? ActiveWalletAddress { get; set; }
    }

    public class PeerDto
    {
        public string Ip { get; set; } = string.Empty;
        public int Port { get; set; }
    }

    public class MerkleProofRequestDto
    {
        public int TxId { get; set; }
    }

    public class MerkleProofResponseDto
    {
        public string Status { get; set; } = "NotFound";
        public int? BlockIndex { get; set; }
        public string? BlockHash { get; set; }
        public Transactions? Transaction { get; set; }
        public List<Service.MerkleProofStep>? Proof { get; set; }
    }