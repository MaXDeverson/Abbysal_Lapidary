namespace Game.Ads
{
    /// <summary>
    /// What the network was paid for one impression of an ad: AdMob's paid event. Handed to
    /// <see cref="IAdsManagerService.AdRevenuePaid"/>.
    /// </summary>
    /// <remarks>
    /// A full screen ad earns once, as it comes on screen; a banner earns on every refresh. The amount is in micros of
    /// <see cref="CurrencyCode"/>: 5000 is 0.005. AdMob sends nothing unless impression-level ad revenue is turned on in
    /// its console (Settings → Account), and a test ad earns 0 with an <see cref="AdRevenuePrecision.Unknown"/>
    /// precision.
    /// </remarks>
    public readonly struct AdRevenue
    {
        /// <summary>Micros in one unit of the currency.</summary>
        public const double MicrosPerUnit = 1000000d;

        /// <summary>
        /// Creates the revenue of one impression. A provider leaves the placement and the network out; the ads manager
        /// fills them in.
        /// </summary>
        public AdRevenue(
            AdType type,
            long valueMicros,
            string currencyCode,
            AdRevenuePrecision precision,
            string placement = null,
            string network = null)
        {
            Type = type;
            ValueMicros = valueMicros;
            CurrencyCode = currencyCode;
            Precision = precision;
            Placement = placement;
            Network = network;
        }

        /// <summary>Which kind of ad earned it.</summary>
        public AdType Type { get; }

        /// <summary>The amount, in micros of <see cref="CurrencyCode"/>.</summary>
        public long ValueMicros { get; }

        /// <summary>The amount in units of <see cref="CurrencyCode"/>: dollars for <c>USD</c>.</summary>
        public double Value
        {
            get { return ValueMicros / MicrosPerUnit; }
        }

        /// <summary>The ISO 4217 code of the currency, <c>USD</c>; AdMob reports this revenue in USD only.</summary>
        public string CurrencyCode { get; }

        /// <summary>How sure the network is of the amount.</summary>
        public AdRevenuePrecision Precision { get; }

        /// <summary>
        /// Where in the game the ad was shown, as <see cref="AdResult.Placement"/> names it: the placement of the full
        /// screen ad of this type shown last, or <c>banner</c>.
        /// </summary>
        public string Placement { get; }

        /// <summary>The ad network, lower case, as <see cref="AdResult.Network"/> names it: <c>admob</c>.</summary>
        public string Network { get; }

        /// <summary>The same revenue, told where the ad was shown and which network showed it.</summary>
        public AdRevenue At(string placement, string network)
        {
            return new AdRevenue(Type, ValueMicros, CurrencyCode, Precision, placement, network);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Type + " (" + Placement + "): " + ValueMicros + " micros " + CurrencyCode + ", " + Precision;
        }
    }

    /// <summary>How sure the network is of an <see cref="AdRevenue"/>. The names are AdMob's precision types.</summary>
    public enum AdRevenuePrecision
    {
        /// <summary>Not known: a test ad, or a source that did not say.</summary>
        Unknown = 0,

        /// <summary>Estimated, from aggregate data.</summary>
        Estimated = 1,

        /// <summary>A value the publisher typed in, such as a manual CPM in a mediation group.</summary>
        PublisherProvided = 2,

        /// <summary>The exact amount paid for this impression.</summary>
        Precise = 3,
    }
}
