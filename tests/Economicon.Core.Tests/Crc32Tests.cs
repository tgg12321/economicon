// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class Crc32Tests
{
    // CRC-32/ISO-HDLC's catalogue check value: the CRC of the ASCII digits "123456789"
    // (https://reveng.sourceforge.io/crc-catalogue/17plus.htm).
    [Test]
    public void Of_TheCatalogueCheckString_IsTheCataloguesCheckValue() =>
        Assert.That(Crc32.Of("123456789"u8), Is.EqualTo(0xCBF43926u));

    // The PNG specification's IEND chunk: an empty data field, so its CRC is the CRC of its type alone, and
    // every PNG ever written ends with these four bytes (W3C PNG 3, section 11.2.4).
    [Test]
    public void Of_TheIendChunkTypeAndItsEmptyData_IsThePublishedIendCrc() =>
        Assert.That(Crc32.Of("IEND"u8), Is.EqualTo(0xAE426082u));
}
