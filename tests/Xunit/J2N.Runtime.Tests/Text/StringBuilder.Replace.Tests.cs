// Source: https://github.com/dotnet/runtime/blob/v9.0.0/src/libraries/System.Runtime/tests/System.Runtime.Tests/System/Text/StringBuilderReplaceTests.cs
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using J2N.Buffers;
using J2N.TestUtilities;
using J2N.TestUtilities.Xunit;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace J2N.Text.Tests
{
    /// <summary>
    /// Contains tests that ensure the correctness (compliance with the BCL) of an <see cref="MutableTextBuffer"/> implementation
    /// including subclasses.
    /// </summary>
    /// <remarks>
    /// J2N: This class does not map exactly to the upstream code. It was refactored to be an abstract class that can be used for testing
    /// multiple implementations of <see cref="MutableTextBuffer"/>. Each implementation is presumed to have the same behavior, but
    /// may have different internal implementations. For example, one implementation may use a buffer that is allocated on the heap,
    /// while another may use a buffer that is allocated from an array pool. The tests in this class are designed to ensure that all
    /// implementations behave correctly and consistently with the BCL.
    /// </remarks>
    public abstract partial class StringBuilder_Tests
    {
        public static IEnumerable<object[]> Replace_TestData()
        {
            yield return new object[] { "", "a", "!", 0, 0, "" };
            yield return new object[] { "aaaabbbbccccdddd", "a", "!", 0, 16, "!!!!bbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "a", "!", 2, 3, "aa!!bbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "a", "!", 4, 1, "aaaabbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "aab", "!", 2, 2, "aaaabbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "aab", "!", 2, 3, "aa!bbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "aa", "!", 0, 16, "!!bbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "aa", "$!", 0, 16, "$!$!bbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "aa", "$!$", 0, 16, "$!$$!$bbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "aaaa", "!", 0, 16, "!bbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "aaaa", "$!", 0, 16, "$!bbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "a", "", 0, 16, "bbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "b", null, 0, 16, "aaaaccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "aaaabbbbccccdddd", "", 0, 16, "" };
            yield return new object[] { "aaaabbbbccccdddd", "aaaabbbbccccdddd", "", 16, 0, "aaaabbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", "aaaabbbbccccdddde", "", 0, 16, "aaaabbbbccccdddd" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", "a", "b", 0, 16, "bbbbbbbbbbbbbbbb" };

            // Regression tests for issues found during initial AI review
            yield return new object[] { "a-a", "a", "ZZ", 0, 3, "ZZ-ZZ" };
            yield return new object[] { "axa", "a", "XX", 0, 3, "XXxXX" };
            yield return new object[] { "abab", "b", "YYY", 0, 4, "aYYYaYYY" };
            yield return new object[] { "a,a,a", "a", "QQ", 0, 5, "QQ,QQ,QQ" };
            yield return new object[] { "foobar", "ba", "oo", 0, 6, "foooor" };

            // Expansion path
            yield return new object[] { "a-a", "a", "XXXXXXXXXXXXXXXXXXXX", 0, 3, "XXXXXXXXXXXXXXXXXXXX-XXXXXXXXXXXXXXXXXXXX" };
            yield return new object[] { "abab", "b", "XXXXXXXXXXXXXXXXXXXX", 0, 4, "aXXXXXXXXXXXXXXXXXXXXaXXXXXXXXXXXXXXXXXXXX" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", "a", "XXXXXXXXXXXXXXXXXXXX", 0, 16, "XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX" };
            yield return new object[] { "abababababababab", "b", "XXXXXXXXXXXXXXXXXXXX", 0, 16, "aXXXXXXXXXXXXXXXXXXXXaXXXXXXXXXXXXXXXXXXXXaXXXXXXXXXXXXXXXXXXXXaXXXXXXXXXXXXXXXXXXXXaXXXXXXXXXXXXXXXXXXXXaXXXXXXXXXXXXXXXXXXXXaXXXXXXXXXXXXXXXXXXXXaXXXXXXXXXXXXXXXXXXXX" };
            yield return new object[] { "a,a,a,a,a,a,a,a", "a", "XXXXXXXXXXXXXXXXXXXX", 0, 15, "XXXXXXXXXXXXXXXXXXXX,XXXXXXXXXXXXXXXXXXXX,XXXXXXXXXXXXXXXXXXXX,XXXXXXXXXXXXXXXXXXXX,XXXXXXXXXXXXXXXXXXXX,XXXXXXXXXXXXXXXXXXXX,XXXXXXXXXXXXXXXXXXXX,XXXXXXXXXXXXXXXXXXXX" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", "aa", "XXXXXXXXXXXXXXXXXXXX", 0, 16, "XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX" };
            yield return new object[] { "abababababababab", "ab", "XXXXXXXXXXXXXXXXXXXX", 0, 16, "XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", "a", "", 0, 16, "" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", "a", "XXXXXXXXXXXXXXXXXXXX", 2, 12, "aaXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXaa" };
            yield return new object[] { "aaaabbbbccccddddaaaabbbbccccdddd", "bbbb", "XXXXXXXXXXXXXXXXXXXX", 0, 32, "aaaaXXXXXXXXXXXXXXXXXXXXccccddddaaaaXXXXXXXXXXXXXXXXXXXXccccdddd" };
            yield return new object[] { "012345678901234567890123456789", "0", "XXXXXXXXXXXXXXXXXXXX", 0, 30, "XXXXXXXXXXXXXXXXXXXX123456789XXXXXXXXXXXXXXXXXXXX123456789XXXXXXXXXXXXXXXXXXXX123456789" };
            yield return new object[] { "xyxyxyxyxyxyxyxy", "xy", "XXXXXXXXXXXXXXXXXXXX", 0, 16, "XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX" };
            yield return new object[] { "startstartstarttartcart55", "art", "_AAABBBCCCDDDEEEFFFGGG_", 0, 25, "st_AAABBBCCCDDDEEEFFFGGG_st_AAABBBCCCDDDEEEFFFGGG_st_AAABBBCCCDDDEEEFFFGGG_t_AAABBBCCCDDDEEEFFFGGG_c_AAABBBCCCDDDEEEFFFGGG_55" };

        }

        [Theory]
        [MemberData(nameof(Replace_TestData))]
        public void Replace_String(string value, string oldValue, string newValue, int startIndex, int count, string expected)
        {
            MutableTextBuffer builder;
            if (startIndex == 0 && count == value.Length)
            {
                // Use Replace(string, string)
                builder = MutableTextBufferFactory(value);
                builder.Replace(oldValue, newValue);
                Assert.Equal(expected, builder.ToString());
            }

            // Use Replace(string, string, int, int)
            builder = MutableTextBufferFactory(value);
            builder.Replace(oldValue, newValue, startIndex, count);
            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(Replace_TestData))]
        public void Replace_CharSpan(string value, string oldValue, string newValue, int startIndex, int count, string expected)
        {
            MutableTextBuffer builder;
            if (startIndex == 0 && count == value.Length)
            {
                // Use Replace(ReadOnlySpan<char>, ReadOnlySpan<char>)
                builder = MutableTextBufferFactory(value);
                builder.Replace(oldValue.AsSpan(), newValue.AsSpan());
                Assert.Equal(expected, builder.ToString());
            }

            // Use Replace(ReadOnlySpan<char>, ReadOnlySpan<char>, int, int)
            builder = MutableTextBufferFactory(value);
            builder.Replace(oldValue.AsSpan(), newValue.AsSpan(), startIndex, count);
            Assert.Equal(expected, builder.ToString());
        }

        public static IEnumerable<object[]> Replace_Overlapping_TestData()
        {
            yield return new object[] { "foobar", TestValue.Literal("ba"), TestValue.Builder(1, 2), 0, 6, "foooor" };
            yield return new object[] { "foobar", TestValue.Builder(3, 2), TestValue.Literal("oo"), 0, 6, "foooor" };
            yield return new object[] { "foobar", TestValue.Builder(3, 2), TestValue.Builder(1, 2), 0, 6, "foooor" };

            yield return new object[] { "foobar", TestValue.Builder(0, 3), TestValue.Literal("awnughcoo"), 0, 6, "awnughcoobar" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(0, 10), TestValue.Literal("qkajelrfvrt"), 0, 16, "qkajelrfvrtccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(0, 11), TestValue.Literal("ncpcaqghbvx"), 0, 16, "ncpcaqghbvxcdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(8, 6), TestValue.Literal("sytssuartco"), 0, 16, "aaaabbbbsytssuartcodd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(10, 5), TestValue.Literal("zuvqimjokw"), 0, 16, "aaaabbbbcczuvqimjokwd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(8, 7), TestValue.Literal("qxwu"), 0, 16, "aaaabbbbqxwud" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(11, 3), TestValue.Literal("fvk"), 0, 16, "aaaabbbbcccfvkdd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(0, 11), TestValue.Literal("ospommcq"), 0, 16, "ospommcqcdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(4, 7), TestValue.Literal("sxkcch"), 0, 16, "aaaasxkcchcdddd" };

            yield return new object[] { "a-a", TestValue.Builder(0, 2), TestValue.Literal("ru"), 0, 3, "rua" };

            yield return new object[] { "axa", TestValue.Builder(0, 2), TestValue.Literal("saa"), 0, 3, "saaa" };

            yield return new object[] { "abab", TestValue.Builder(0, 3), TestValue.Literal("fxfzsrafz"), 0, 4, "fxfzsrafzb" };

            yield return new object[] { "a,a,a", TestValue.Builder(0, 3), TestValue.Literal("kgedapdod"), 0, 5, "kgedapdod,a" };

            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(10, 2), TestValue.Literal("rjhyd"), 0, 16, "rjhydrjhydrjhydrjhydrjhydrjhydrjhydrjhyd" };

            yield return new object[] { "abababababababab", TestValue.Builder(8, 7), TestValue.Literal("rh"), 0, 16, "rhbrhb" };

            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(3, 6), TestValue.Literal("bpfipvgutquq"), 0, 16, "bpfipvgutquqbpfipvgutquqaaaa" };

            yield return new object[] { "abababababababab", TestValue.Builder(0, 9), TestValue.Literal("yzqiancsjfvb"), 0, 16, "yzqiancsjfvbbababab" };

            yield return new object[] { "a,a,a,a,a,a,a,a", TestValue.Builder(8, 4), TestValue.Literal("eibikrujygzo"), 0, 15, "eibikrujygzoeibikrujygzoeibikrujygzoa,a" };

            yield return new object[] { "aaaabbbbccccddddaaaabbbbccccdddd", TestValue.Builder(11, 7), TestValue.Literal("c"), 0, 32, "aaaabbbbccccaabbbbccccdddd" };

            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(24, 2), TestValue.Literal("r"), 0, 30, "0123r67890123r67890123r6789" };

            yield return new object[] { "xyxyxyxyxyxyxyxy", TestValue.Builder(7, 3), TestValue.Literal("ehlkxuts"), 0, 16, "xehlkxutsxehlkxutsxehlkxutsxehlkxuts" };

            yield return new object[] { "startstartstarttartcart55", TestValue.Builder(19, 3), TestValue.Literal("mspea"), 0, 25, "startstartstarttartmspeat55" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(7, 7), TestValue.Literal("mshn"), 2, 3, "aaaabbbbccccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(1, 11), TestValue.Literal(""), 4, 4, "aaaabbbbccccdddd" };

            yield return new object[] { "abababababab", TestValue.Builder(5, 6), TestValue.Literal("dpykxl"), 2, 8, "abadpykxlbab" };

            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(11, 4), TestValue.Literal("xeyyakqsoe"), 2, 12, "aaxeyyakqsoexeyyakqsoexeyyakqsoeaa" };

            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", TestValue.Builder(3, 17), TestValue.Literal("hbvdwil"), 0, 26, "abchbvdwiluvwxyz" };

            yield return new object[] { "foobar", TestValue.Builder(1, 4), TestValue.Literal("ytpzxz"), 0, 6, "fytpzxzr" };
            yield return new object[] { "foobar", TestValue.Literal("ba"), TestValue.Builder(0, 2), 0, 6, "foofor" };
            yield return new object[] { "foobar", TestValue.Builder(1, 4), TestValue.Builder(0, 2), 0, 6, "ffor" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(6, 2), TestValue.Literal("gao"), 0, 16, "aaaagaogaoccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("a"), TestValue.Builder(5, 6), 0, 16, "bbbcccbbbcccbbbcccbbbcccbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(6, 2), TestValue.Builder(5, 6), 0, 16, "aaaabbbcccbbbcccccccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(4, 10), TestValue.Literal("ceoeedxlv"), 0, 16, "aaaaceoeedxlvdd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aa"), TestValue.Builder(5, 6), 0, 16, "bbbcccbbbcccbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(4, 10), TestValue.Builder(5, 6), 0, 16, "aaaabbbcccdd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(5, 6), TestValue.Literal("xnm"), 0, 16, "aaaabxnmcdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aa"), TestValue.Builder(5, 5), 0, 16, "bbbccbbbccbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(5, 6), TestValue.Builder(5, 5), 0, 16, "aaaabbbbcccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(1, 5), TestValue.Literal("ammrnkotzg"), 0, 16, "aammrnkotzgbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aaaa"), TestValue.Builder(0, 9), 0, 16, "aaaabbbbcbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(1, 5), TestValue.Builder(0, 9), 0, 16, "aaaaabbbbcbbccccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(2, 6), TestValue.Literal("cxzxlpibra"), 0, 16, "aacxzxlpibraccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aaaa"), TestValue.Builder(11, 3), 0, 16, "cddbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(2, 6), TestValue.Builder(11, 3), 0, 16, "aacddccccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(11, 3), TestValue.Literal(""), 0, 16, "aaaabbbbcccdd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("a"), TestValue.Builder(1, 9), 0, 16, "aaabbbbccaaabbbbccaaabbbbccaaabbbbccbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(11, 3), TestValue.Builder(1, 9), 0, 16, "aaaabbbbcccaaabbbbccdd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(8, 4), TestValue.Literal("muthgz"), 0, 16, "aaaabbbbmuthgzdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("bbbb"), TestValue.Builder(5, 3), 0, 16, "aaaabbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(8, 4), TestValue.Builder(5, 3), 0, 16, "aaaabbbbbbbdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(11, 3), TestValue.Literal("svrr"), 0, 16, "aaaabbbbcccsvrrdd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aaaabbbbccccdddd"), TestValue.Builder(1, 7), 0, 16, "aaabbbb" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(11, 3), TestValue.Builder(1, 7), 0, 16, "aaaabbbbcccaaabbbbdd" };

            yield return new object[] { "a-a", TestValue.Builder(0, 2), TestValue.Literal("ljnct"), 0, 3, "ljncta" };
            yield return new object[] { "a-a", TestValue.Literal("a"), TestValue.Builder(0, 2), 0, 3, "a--a-" };
            yield return new object[] { "a-a", TestValue.Builder(0, 2), TestValue.Builder(0, 2), 0, 3, "a-a" };

            yield return new object[] { "axa", TestValue.Builder(0, 2), TestValue.Literal("orhet"), 0, 3, "orheta" };
            yield return new object[] { "axa", TestValue.Literal("a"), TestValue.Builder(0, 2), 0, 3, "axxax" };
            yield return new object[] { "axa", TestValue.Builder(0, 2), TestValue.Builder(0, 2), 0, 3, "axa" };

            yield return new object[] { "abab", TestValue.Builder(0, 2), TestValue.Literal("sqygaef"), 0, 4, "sqygaefsqygaef" };
            yield return new object[] { "abab", TestValue.Literal("b"), TestValue.Builder(0, 3), 0, 4, "aabaaaba" };
            yield return new object[] { "abab", TestValue.Builder(0, 2), TestValue.Builder(0, 3), 0, 4, "abaaba" };

            yield return new object[] { "a,a,a", TestValue.Builder(0, 2), TestValue.Literal("lxtdplriigua"), 0, 5, "lxtdplriigualxtdplriiguaa" };
            yield return new object[] { "a,a,a", TestValue.Literal("a"), TestValue.Builder(0, 3), 0, 5, "a,a,a,a,a,a" };
            yield return new object[] { "a,a,a", TestValue.Builder(0, 2), TestValue.Builder(0, 3), 0, 5, "a,aa,aa" };

            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(2, 11), TestValue.Literal("bloyxvsbi"), 0, 16, "bloyxvsbiaaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Literal("a"), TestValue.Builder(6, 3), 0, 16, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(2, 11), TestValue.Builder(6, 3), 0, 16, "aaaaaaaa" };

            yield return new object[] { "abababababababab", TestValue.Builder(2, 12), TestValue.Literal("mtdpgylickm"), 0, 16, "mtdpgylickmabab" };
            yield return new object[] { "abababababababab", TestValue.Literal("b"), TestValue.Builder(1, 9), 0, 16, "abababababababababababababababababababababababababababababababababababababababab" };
            yield return new object[] { "abababababababab", TestValue.Builder(2, 12), TestValue.Builder(1, 9), 0, 16, "babababababab" };

            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(2, 11), TestValue.Literal("y"), 0, 16, "yaaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Literal("aa"), TestValue.Builder(11, 3), 0, 16, "aaaaaaaaaaaaaaaaaaaaaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(2, 11), TestValue.Builder(11, 3), 0, 16, "aaaaaaaa" };

            yield return new object[] { "abababababababab", TestValue.Builder(2, 7), TestValue.Literal("tb"), 0, 16, "tbbtbb" };
            yield return new object[] { "abababababababab", TestValue.Literal("ab"), TestValue.Builder(0, 5), 0, 16, "ababaababaababaababaababaababaababaababa" };
            yield return new object[] { "abababababababab", TestValue.Builder(2, 7), TestValue.Builder(0, 5), 0, 16, "abababababab" };

            yield return new object[] { "a,a,a,a,a,a,a,a", TestValue.Builder(0, 2), TestValue.Literal("dpgdjzdtqarh"), 0, 15, "dpgdjzdtqarhdpgdjzdtqarhdpgdjzdtqarhdpgdjzdtqarhdpgdjzdtqarhdpgdjzdtqarhdpgdjzdtqarha" };
            yield return new object[] { "a,a,a,a,a,a,a,a", TestValue.Literal("a"), TestValue.Builder(10, 4), 0, 15, "a,a,,a,a,,a,a,,a,a,,a,a,,a,a,,a,a,,a,a," };
            yield return new object[] { "a,a,a,a,a,a,a,a", TestValue.Builder(0, 2), TestValue.Builder(10, 4), 0, 15, "a,a,a,a,a,a,a,a,a,a,a,a,a,a,a" };

            yield return new object[] { "aaaabbbbccccddddaaaabbbbccccdddd", TestValue.Builder(15, 2), TestValue.Literal("lguz"), 0, 32, "aaaabbbbccccdddlguzaaabbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccddddaaaabbbbccccdddd", TestValue.Literal("bbbb"), TestValue.Builder(10, 14), 0, 32, "aaaaccddddaaaabbbbccccddddaaaaccddddaaaabbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccddddaaaabbbbccccdddd", TestValue.Builder(15, 2), TestValue.Builder(10, 14), 0, 32, "aaaabbbbccccdddccddddaaaabbbbaaabbbbccccdddd" };

            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(17, 10), TestValue.Literal("mdusl"), 0, 30, "0123456mduslmdusl789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Literal("0"), TestValue.Builder(18, 3), 0, 30, "890123456789890123456789890123456789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(17, 10), TestValue.Builder(18, 3), 0, 30, "0123456890890789" };

            yield return new object[] { "xyxyxyxyxyxyxyxy", TestValue.Builder(2, 6), TestValue.Literal("uncdzob"), 0, 16, "uncdzobuncdzobxyxy" };
            yield return new object[] { "xyxyxyxyxyxyxyxy", TestValue.Literal("xy"), TestValue.Builder(5, 7), 0, 16, "yxyxyxyyxyxyxyyxyxyxyyxyxyxyyxyxyxyyxyxyxyyxyxyxyyxyxyxy" };
            yield return new object[] { "xyxyxyxyxyxyxyxy", TestValue.Builder(2, 6), TestValue.Builder(5, 7), 0, 16, "yxyxyxyyxyxyxyxyxy" };

            yield return new object[] { "startstartstarttartcart55", TestValue.Builder(20, 4), TestValue.Literal("kycwzhwmijfg"), 0, 25, "startstartstarttartckycwzhwmijfg5" };
            yield return new object[] { "startstartstarttartcart55", TestValue.Literal("art"), TestValue.Builder(20, 3), 0, 25, "startstartstarttartcart55" };
            yield return new object[] { "startstartstarttartcart55", TestValue.Builder(20, 4), TestValue.Builder(20, 3), 0, 25, "startstartstarttartcart5" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(7, 3), TestValue.Literal("ktxwmfyzrgfi"), 2, 3, "aaaabbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("a"), TestValue.Builder(8, 5), 2, 3, "aaccccdccccdbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(7, 3), TestValue.Builder(8, 5), 2, 3, "aaaabbbbccccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(6, 3), TestValue.Literal("pkjathsuu"), 4, 4, "aaaabbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("bb"), TestValue.Builder(9, 4), 4, 4, "aaaacccdcccdccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(6, 3), TestValue.Builder(9, 4), 4, 4, "aaaabbbbccccdddd" };

            yield return new object[] { "abababababab", TestValue.Builder(4, 6), TestValue.Literal("u"), 2, 8, "abuabab" };
            yield return new object[] { "abababababab", TestValue.Literal("ab"), TestValue.Builder(3, 8), 2, 8, "abbabababababababababababababababaab" };
            yield return new object[] { "abababababab", TestValue.Builder(4, 6), TestValue.Builder(3, 8), 2, 8, "abbabababaabab" };

            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(8, 7), TestValue.Literal("lhemo"), 2, 12, "aalhemoaaaaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Literal("a"), TestValue.Builder(6, 2), 2, 12, "aaaaaaaaaaaaaaaaaaaaaaaaaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(8, 7), TestValue.Builder(6, 2), 2, 12, "aaaaaaaaaaa" };

            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", TestValue.Builder(16, 3), TestValue.Literal("yv"), 0, 26, "abcdefghijklmnopyvtuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", TestValue.Literal("abcdefghijklmnopqrstuvwxyz"), TestValue.Builder(21, 3), 0, 26, "vwx" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", TestValue.Builder(16, 3), TestValue.Builder(21, 3), 0, 26, "abcdefghijklmnopvwxtuvwxyz" };


            yield return new object[] { "foobar", TestValue.Builder(0, 2), TestValue.Literal("dkyukhupa"), 0, 6, "dkyukhupaobar" };
            yield return new object[] { "foobar", TestValue.Literal("ba"), TestValue.Builder(1, 2), 0, 6, "foooor" };
            yield return new object[] { "foobar", TestValue.Builder(0, 2), TestValue.Builder(1, 2), 0, 6, "ooobar" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(11, 4), TestValue.Literal("fspxuic"), 0, 16, "aaaabbbbcccfspxuicd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("a"), TestValue.Builder(4, 3), 0, 16, "bbbbbbbbbbbbbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(11, 4), TestValue.Builder(4, 3), 0, 16, "aaaabbbbcccbbbd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(7, 8), TestValue.Literal(""), 0, 16, "aaaabbbd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aa"), TestValue.Builder(5, 6), 0, 16, "bbbcccbbbcccbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(7, 8), TestValue.Builder(5, 6), 0, 16, "aaaabbbbbbcccd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(10, 3), TestValue.Literal("hlq"), 0, 16, "aaaabbbbcchlqddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aa"), TestValue.Builder(10, 5), 0, 16, "ccdddccdddbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(10, 3), TestValue.Builder(10, 5), 0, 16, "aaaabbbbccccdddddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(3, 8), TestValue.Literal("nvrzkvybkqr"), 0, 16, "aaanvrzkvybkqrcdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aaaa"), TestValue.Builder(0, 8), 0, 16, "aaaabbbbbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(3, 8), TestValue.Builder(0, 8), 0, 16, "aaaaaaabbbbcdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(1, 7), TestValue.Literal("cf"), 0, 16, "acfccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aaaa"), TestValue.Builder(10, 3), 0, 16, "ccdbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(1, 7), TestValue.Builder(10, 3), 0, 16, "accdccccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(5, 7), TestValue.Literal("rhcgwvbjuhmp"), 0, 16, "aaaabrhcgwvbjuhmpdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("a"), TestValue.Builder(11, 2), 0, 16, "cdcdcdcdbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(5, 7), TestValue.Builder(11, 2), 0, 16, "aaaabcddddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(6, 4), TestValue.Literal(""), 0, 16, "aaaabbccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("bbbb"), TestValue.Builder(7, 6), 0, 16, "aaaabccccdccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(6, 4), TestValue.Builder(7, 6), 0, 16, "aaaabbbccccdccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(9, 5), TestValue.Literal("rlfpirao"), 0, 16, "aaaabbbbcrlfpiraodd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("aaaabbbbccccdddd"), TestValue.Builder(10, 2), 0, 16, "cc" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(9, 5), TestValue.Builder(10, 2), 0, 16, "aaaabbbbcccdd" };

            yield return new object[] { "a-a", TestValue.Builder(0, 2), TestValue.Literal("mvgf"), 0, 3, "mvgfa" };
            yield return new object[] { "a-a", TestValue.Literal("a"), TestValue.Builder(0, 2), 0, 3, "a--a-" };
            yield return new object[] { "a-a", TestValue.Builder(0, 2), TestValue.Builder(0, 2), 0, 3, "a-a" };

            yield return new object[] { "axa", TestValue.Builder(0, 2), TestValue.Literal("qwjloae"), 0, 3, "qwjloaea" };
            yield return new object[] { "axa", TestValue.Literal("a"), TestValue.Builder(0, 2), 0, 3, "axxax" };
            yield return new object[] { "axa", TestValue.Builder(0, 2), TestValue.Builder(0, 2), 0, 3, "axa" };

            yield return new object[] { "abab", TestValue.Builder(0, 3), TestValue.Literal("lb"), 0, 4, "lbb" };
            yield return new object[] { "abab", TestValue.Literal("b"), TestValue.Builder(0, 2), 0, 4, "aabaab" };
            yield return new object[] { "abab", TestValue.Builder(0, 3), TestValue.Builder(0, 2), 0, 4, "abb" };

            yield return new object[] { "a,a,a", TestValue.Builder(0, 2), TestValue.Literal("efhf"), 0, 5, "efhfefhfa" };
            yield return new object[] { "a,a,a", TestValue.Literal("a"), TestValue.Builder(0, 3), 0, 5, "a,a,a,a,a,a" };
            yield return new object[] { "a,a,a", TestValue.Builder(0, 2), TestValue.Builder(0, 3), 0, 5, "a,aa,aa" };

            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(6, 4), TestValue.Literal(""), 0, 16, "" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Literal("a"), TestValue.Builder(6, 7), 0, 16, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(6, 4), TestValue.Builder(6, 7), 0, 16, "aaaaaaaaaaaaaaaaaaaaaaaaaaaa" };

            yield return new object[] { "abababababababab", TestValue.Builder(1, 9), TestValue.Literal("adq"), 0, 16, "aadqababab" };
            yield return new object[] { "abababababababab", TestValue.Literal("b"), TestValue.Builder(4, 11), 0, 16, "aabababababaaabababababaaabababababaaabababababaaabababababaaabababababaaabababababaaabababababa" };
            yield return new object[] { "abababababababab", TestValue.Builder(1, 9), TestValue.Builder(4, 11), 0, 16, "aabababababaababab" };

            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(3, 6), TestValue.Literal("twfnonzpltx"), 0, 16, "twfnonzpltxtwfnonzpltxaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Literal("aa"), TestValue.Builder(7, 7), 0, 16, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(3, 6), TestValue.Builder(7, 7), 0, 16, "aaaaaaaaaaaaaaaaaa" };

            yield return new object[] { "abababababababab", TestValue.Builder(11, 2), TestValue.Literal("uopqiqa"), 0, 16, "auopqiqauopqiqauopqiqauopqiqauopqiqauopqiqauopqiqab" };
            yield return new object[] { "abababababababab", TestValue.Literal("ab"), TestValue.Builder(3, 12), 0, 16, "babababababababababababababababababababababababababababababababababababababababababababababababa" };
            yield return new object[] { "abababababababab", TestValue.Builder(11, 2), TestValue.Builder(3, 12), 0, 16, "ababababababababababababababababababababababababababababababababababababababababababab" };

            yield return new object[] { "a,a,a,a,a,a,a,a", TestValue.Builder(0, 4), TestValue.Literal("qvkkfre"), 0, 15, "qvkkfreqvkkfreqvkkfrea,a" };
            yield return new object[] { "a,a,a,a,a,a,a,a", TestValue.Literal("a"), TestValue.Builder(10, 3), 0, 15, "a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a" };
            yield return new object[] { "a,a,a,a,a,a,a,a", TestValue.Builder(0, 4), TestValue.Builder(10, 3), 0, 15, "a,aa,aa,aa,a" };

            yield return new object[] { "aaaabbbbccccddddaaaabbbbccccdddd", TestValue.Builder(16, 2), TestValue.Literal("sqq"), 0, 32, "sqqsqqbbbbccccddddsqqsqqbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccddddaaaabbbbccccdddd", TestValue.Literal("bbbb"), TestValue.Builder(24, 7), 0, 32, "aaaaccccdddccccddddaaaaccccdddccccdddd" };
            yield return new object[] { "aaaabbbbccccddddaaaabbbbccccdddd", TestValue.Builder(16, 2), TestValue.Builder(24, 7), 0, 32, "ccccdddccccdddbbbbccccddddccccdddccccdddbbbbccccdddd" };

            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(1, 8), TestValue.Literal("grcmqlunubrt"), 0, 30, "0grcmqlunubrt90grcmqlunubrt90grcmqlunubrt9" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Literal("0"), TestValue.Builder(17, 8), 0, 30, "789012341234567897890123412345678978901234123456789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(1, 8), TestValue.Builder(17, 8), 0, 30, "078901234907890123490789012349" };

            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(24, 2), TestValue.Literal("vprcnrmed"), 0, 30, "0123vprcnrmed67890123vprcnrmed67890123vprcnrmed6789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Literal("0"), TestValue.Builder(23, 2), 0, 30, "341234567893412345678934123456789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(24, 2), TestValue.Builder(23, 2), 0, 30, "012334678901233467890123346789" };

            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(11, 4), TestValue.Literal("nnodfp"), 0, 30, "0nnodfp567890nnodfp567890nnodfp56789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Literal("0"), TestValue.Builder(17, 8), 0, 30, "789012341234567897890123412345678978901234123456789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(11, 4), TestValue.Builder(17, 8), 0, 30, "078901234567890789012345678907890123456789" };

            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(3, 2), TestValue.Literal("hras"), 0, 30, "012hras56789012hras56789012hras56789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Literal("0"), TestValue.Builder(1, 19), 0, 30, "123456789012345678912345678912345678901234567891234567891234567890123456789123456789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(3, 2), TestValue.Builder(1, 19), 0, 30, "012123456789012345678956789012123456789012345678956789012123456789012345678956789" };

            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(14, 8), TestValue.Literal("e"), 0, 30, "0123e23e23456789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Literal("0"), TestValue.Builder(10, 10), 0, 30, "012345678912345678901234567891234567890123456789123456789" };
            yield return new object[] { "012345678901234567890123456789", TestValue.Builder(14, 8), TestValue.Builder(10, 10), 0, 30, "0123012345678923012345678923456789" };

            yield return new object[] { "xyxyxyxyxyxyxyxy", TestValue.Builder(0, 6), TestValue.Literal("ybkzztsmyzzx"), 0, 16, "ybkzztsmyzzxybkzztsmyzzxxyxy" };
            yield return new object[] { "xyxyxyxyxyxyxyxy", TestValue.Literal("xy"), TestValue.Builder(7, 2), 0, 16, "yxyxyxyxyxyxyxyx" };
            yield return new object[] { "xyxyxyxyxyxyxyxy", TestValue.Builder(0, 6), TestValue.Builder(7, 2), 0, 16, "yxyxxyxy" };

            yield return new object[] { "startstartstarttartcart55", TestValue.Builder(5, 12), TestValue.Literal("qvagbksp"), 0, 25, "startqvagbksprtcart55" };
            yield return new object[] { "startstartstarttartcart55", TestValue.Literal("art"), TestValue.Builder(16, 4), 0, 25, "startcstartcstartctartccartc55" };
            yield return new object[] { "startstartstarttartcart55", TestValue.Builder(5, 12), TestValue.Builder(16, 4), 0, 25, "startartcrtcart55" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(3, 9), TestValue.Literal("sbr"), 2, 3, "aaaabbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("a"), TestValue.Builder(9, 6), 2, 3, "aacccdddcccdddbbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(3, 9), TestValue.Builder(9, 6), 2, 3, "aaaabbbbccccdddd" };

            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(5, 10), TestValue.Literal("lvxevy"), 4, 4, "aaaabbbbccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Literal("bb"), TestValue.Builder(6, 9), 4, 4, "aaaabbccccdddbbccccdddccccdddd" };
            yield return new object[] { "aaaabbbbccccdddd", TestValue.Builder(5, 10), TestValue.Builder(6, 9), 4, 4, "aaaabbbbccccdddd" };

            yield return new object[] { "abababababab", TestValue.Builder(3, 6), TestValue.Literal("nwm"), 2, 8, "abanwmbab" };
            yield return new object[] { "abababababab", TestValue.Literal("ab"), TestValue.Builder(1, 4), 2, 8, "abbabababababababaab" };
            yield return new object[] { "abababababab", TestValue.Builder(3, 6), TestValue.Builder(1, 4), 2, 8, "ababababab" };

            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(7, 4), TestValue.Literal("hygkmnrwzl"), 2, 12, "aahygkmnrwzlhygkmnrwzlhygkmnrwzlaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Literal("a"), TestValue.Builder(3, 11), 2, 12, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" };
            yield return new object[] { "aaaaaaaaaaaaaaaa", TestValue.Builder(7, 4), TestValue.Builder(3, 11), 2, 12, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" };

            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", TestValue.Builder(13, 8), TestValue.Literal(""), 0, 26, "abcdefghijklmvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", TestValue.Literal("abcdefghijklmnopqrstuvwxyz"), TestValue.Builder(10, 7), 0, 26, "klmnopq" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", TestValue.Builder(13, 8), TestValue.Builder(10, 7), 0, 26, "abcdefghijklmklmnopqvwxyz" };

            // Exercise pooled snapshot path (> CharStackBufferSize) for aliased oldValue.
            yield return new object[] { "a012345678901234567890123456789012345678901234567890123456789012345", TestValue.Builder(0, 65), TestValue.Literal("X"), 0, 66, "X45" };

            // Exercise pooled snapshot path (> CharStackBufferSize) for aliased newValue.
            yield return new object[] { "x012345678901234567890123456789012345678901234567890123456789012345", TestValue.Literal("x"), TestValue.Builder(1, 65), 0, 66, "01234567890123456789012345678901234567890123456789012345678901234" + "012345678901234567890123456789012345678901234567890123456789012345" };

            // Exercise pooled snapshot path (> CharStackBufferSize) when both values alias.
            yield return new object[] { "a012345678901234567890123456789012345678901234567890123456789012345", TestValue.Builder(0, 65), TestValue.Builder(1, 65), 0, 66, "0123456789012345678901234567890123456789012345678901234567890123445" };
        }

#nullable enable
        internal readonly record struct TestValue
        {
            public string? Value { get; init; }
            public int StartIndex { get; init; }
            public int Length { get; init; }
            public bool FromBuilder { get; init; }

            public ReadOnlySpan<char> GetSpan(MutableTextBuffer builder)
                => FromBuilder
                    ? builder.AsSpan(StartIndex, Length)
                    : Value.AsSpan();

            // Handy for comparing against StringBuilder without changing the test data
            //public ReadOnlySpan<char> GetSpan(StringBuilder builder)
            //    => FromBuilder
            //        ? builder.ToString(StartIndex, Length).AsSpan()
            //        : Value.AsSpan();

            internal static TestValue Literal(string value)
                => new() { Value = value };

            internal static TestValue Builder(int start, int length)
                => new() { FromBuilder = true, StartIndex = start, Length = length };
        }

#nullable restore

        [Theory]
        [MemberData(nameof(Replace_Overlapping_TestData))]
        internal void Replace_CharSpan_Overlapping(string value, TestValue oldValue, TestValue newValue, int startIndex, int count, string expected)
        {
            MutableTextBuffer builder;
            if (startIndex == 0 && count == value.Length)
            {
                builder = MutableTextBufferFactory(value);
                builder.Replace(oldValue.GetSpan(builder), newValue.GetSpan(builder));
                Assert.Equal(expected, builder.ToString());
            }
            builder = MutableTextBufferFactory(value);
            builder.Replace(oldValue.GetSpan(builder), newValue.GetSpan(builder), startIndex, count);
            Assert.Equal(expected, builder.ToString());
        }

        // J2N: Multiple chunks not supported
        //[Fact]
        //public void Replace_StringBuilderWithMultipleChunks()
        //{
        //    MutableTextBuffer builder = OpenStringBuilderTests.StringBuilderWithMultipleChunks();
        //    Replace(builder, "a", "b", builder.Length - 10, 10);
        //    Assert.Equal(new string('a', builder.Length - 10) + new string('b', 10), builder.ToString());
        //}

        [Fact]
        public void Replace_String_Large()
        {
            MutableTextBuffer builder = MutableTextBufferFactory(s_chunkSplitSource);
            builder.Replace("a", "b", builder.Length - 10, 10);
            Assert.Equal(new string('a', builder.Length - 10) + new string('b', 10), builder.ToString());
        }

        [Fact]
        public void Replace_CharSpan_Large()
        {
            MutableTextBuffer builder = MutableTextBufferFactory(s_chunkSplitSource);
            builder.Replace("a".AsSpan(), "b".AsSpan(), builder.Length - 10, 10);
            Assert.Equal(new string('a', builder.Length - 10) + new string('b', 10), builder.ToString());
        }

        // J2N: Multiple chunks not supported
        //[Fact]
        //public void Replace_StringBuilderWithMultipleChunks_WholeString()
        //{
        //    MutableTextBuffer builder = OpenStringBuilderTests.StringBuilderWithMultipleChunks();
        //    Replace(builder, builder.ToString(), "");
        //    Assert.Same(string.Empty, builder.ToString());
        //}

        [Fact]
        public void Replace_String_WholeString()
        {
            MutableTextBuffer builder = MutableTextBufferFactory(s_chunkSplitSource);
            builder.Replace(builder.ToString(), "");
            Assert.Same(string.Empty, builder.ToString());
        }

        [Fact]
        public void Replace_CharSpan_WholeString()
        {
            MutableTextBuffer builder = MutableTextBufferFactory(s_chunkSplitSource);
            builder.Replace(builder.ToString().AsSpan(), "".AsSpan());
            Assert.Same(string.Empty, builder.ToString());
        }

        // J2N: Multiple chunks not supported
        //[Fact]
        //public void Replace_StringBuilderWithMultipleChunks_LongString()
        //{
        //    MutableTextBuffer builder = OpenStringBuilderTests.StringBuilderWithMultipleChunks();
        //    Replace(builder, builder.ToString() + "b", "");
        //    Assert.Equal(OpenStringBuilderTests.s_chunkSplitSource, builder.ToString());
        //}

        [Fact]
        public void Replace_String_LongString()
        {
            MutableTextBuffer builder = MutableTextBufferFactory(s_chunkSplitSource);
            builder.Replace(builder.ToString() + "b", "");
            Assert.Equal(s_chunkSplitSource, builder.ToString());
        }

        [Fact]
        public void Replace_CharSpan_LongString()
        {
            MutableTextBuffer builder = MutableTextBufferFactory(s_chunkSplitSource);
            string findString = builder.ToString() + "b";
            builder.Replace(findString.AsSpan(), "".AsSpan());
            Assert.Equal(s_chunkSplitSource, builder.ToString());
        }

        [Fact]
        public void Replace_String_Invalid()
        {
            var builder = MutableTextBufferFactory(0, 5);
            builder.Append("Hello");

            AssertExtensions.Throws<ArgumentNullException>("oldValue", () => builder.Replace(null, "")); // Old value is null
            AssertExtensions.Throws<ArgumentNullException>("oldValue", () => builder.Replace(null, "a", 0, 0)); // Old value is null

            AssertExtensions.Throws<ArgumentException>("oldValue", () => builder.Replace("", "a")); // Old value is empty
            AssertExtensions.Throws<ArgumentException>("oldValue", () => builder.Replace("", "a", 0, 0)); // Old value is empty

            AssertExtensions.Throws<ArgumentOutOfRangeException>("requiredLength", () => builder.Replace("o", "oo")); // New length > builder.MaxCapacity
            AssertExtensions.Throws<ArgumentOutOfRangeException>("requiredLength", () => builder.Replace("o", "oo", 0, 5)); // New length > builder.MaxCapacity

            AssertExtensions.Throws<ArgumentOutOfRangeException>("startIndex", () => builder.Replace("a", "b", -1, 0)); // Start index < 0
            AssertExtensions.Throws<ArgumentOutOfRangeException>("count", () => builder.Replace("a", "b", 0, -1)); // Count < 0

            AssertExtensions.Throws<ArgumentOutOfRangeException>("startIndex", () => builder.Replace("a", "b", 6, 0)); // Count + start index > builder.Length
            AssertExtensions.Throws<ArgumentOutOfRangeException>("count", () => builder.Replace("a", "b", 5, 1)); // Count + start index > builder.Length
            AssertExtensions.Throws<ArgumentOutOfRangeException>("count", () => builder.Replace("a", "b", 4, 2)); // Count + start index > builder.Length
        }

        [Fact]
        public void Replace_CharSpan_Invalid()
        {
            var builder = MutableTextBufferFactory(0, 5);
            builder.Append("Hello");

            AssertExtensions.Throws<ArgumentException>("oldValue", () => builder.Replace("".AsSpan(), "a".AsSpan())); // Old value is empty
            AssertExtensions.Throws<ArgumentException>("oldValue", () => builder.Replace("".AsSpan(), "a".AsSpan(), 0, 0)); // Old value is empty

            AssertExtensions.Throws<ArgumentOutOfRangeException>("requiredLength", () => builder.Replace("o".AsSpan(), "oo".AsSpan())); // New length > builder.MaxCapacity
            AssertExtensions.Throws<ArgumentOutOfRangeException>("requiredLength", () => builder.Replace("o".AsSpan(), "oo".AsSpan(), 0, 5)); // New length > builder.MaxCapacity

            AssertExtensions.Throws<ArgumentOutOfRangeException>("startIndex", () => builder.Replace("a".AsSpan(), "b".AsSpan(), -1, 0)); // Start index < 0
            AssertExtensions.Throws<ArgumentOutOfRangeException>("count", () => builder.Replace("a".AsSpan(), "b".AsSpan(), 0, -1)); // Count < 0

            AssertExtensions.Throws<ArgumentOutOfRangeException>("startIndex", () => builder.Replace("a".AsSpan(), "b".AsSpan(), 6, 0)); // Count + start index > builder.Length
            AssertExtensions.Throws<ArgumentOutOfRangeException>("count", () => builder.Replace("a".AsSpan(), "b".AsSpan(), 5, 1)); // Count + start index > builder.Length
            AssertExtensions.Throws<ArgumentOutOfRangeException>("count", () => builder.Replace("a".AsSpan(), "b".AsSpan(), 4, 2)); // Count + start index > builder.Length
        }

        public static IEnumerable<object[]> Replace_Int32_Int32_TestData()
        {
            yield return new object[] { "", 0, 0, "abc", "abc" };
            yield return new object[] { "abcdef", 0, 0, "X", "Xabcdef" };
            yield return new object[] { "abcdef", 6, 0, "X", "abcdefX" };
            yield return new object[] { "abcdef", 2, 0, "XYZ", "abXYZcdef" };

            yield return new object[] { "abcdef", 0, 2, "XY", "XYcdef" };
            yield return new object[] { "abcdef", 2, 2, "XY", "abXYef" };
            yield return new object[] { "abcdef", 4, 2, "XY", "abcdXY" };

            yield return new object[] { "abcdef", 2, 2, "WXYZ", "abWXYZef" };
            yield return new object[] { "abcdef", 2, 3, "Q", "abQf" };
            yield return new object[] { "abcdef", 2, 3, "", "abf" };

            // Count extends past end (Harmony/JDK semantics)
            yield return new object[] { "abcdef", 4, 100, "XYZ", "abcdXYZ" };
            yield return new object[] { "abcdef", 6, 100, "XYZ", "abcdefXYZ" };

            yield return new object[] { "0123456789", 3, 4, "abcdef", "012abcdef789" };
            yield return new object[] { "The quick brown fox", 4, 5, "slow", "The slow brown fox" };
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_TestData))]
        public void Replace_Int32_Int32_String(string value, int startIndex, int count, string newValue, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);

            builder.Replace(startIndex, count, newValue);

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_TestData))]
        public void Replace_Int32_Int32_CharSpan(string value, int startIndex, int count, string newValue, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);

            builder.Replace(startIndex, count, newValue.AsSpan());

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_TestData))]
        public void Replace_Int32_Int32_StringBuilder(string value, int startIndex, int count, string newValue, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);

            builder.Replace(startIndex, count, new StringBuilder(newValue));

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_TestData))]
        public void Replace_Int32_Int32_ICharSequence(string value, int startIndex, int count, string newValue, string expected)
        {
            {
                MutableTextBuffer builder = MutableTextBufferFactory(value);
                ICharSequence sequence = new SpannableCharSequence(newValue.AsMemory());
                builder.Replace(startIndex, count, sequence);
                Assert.Equal(expected, builder.ToString());
            }

            {
                MutableTextBuffer builder = MutableTextBufferFactory(value);
                ICharSequence sequence = new CopyableCharSequence(newValue.AsMemory());
                builder.Replace(startIndex, count, sequence);
                Assert.Equal(expected, builder.ToString());
            }

            {
                MutableTextBuffer builder = MutableTextBufferFactory(value);
                ICharSequence sequence = new SpanCopyableCharSequence(newValue.AsMemory());
                builder.Replace(startIndex, count, sequence);
                Assert.Equal(expected, builder.ToString());
            }

            {
                MutableTextBuffer builder = MutableTextBufferFactory(value);
                ICharSequence sequence = new SimpleCharSequence(newValue.AsMemory());
                builder.Replace(startIndex, count, sequence);
                Assert.Equal(expected, builder.ToString());
            }
        }

        public static IEnumerable<object[]> Replace_Int32_Int32_Invalid_TestData()
        {
            // value, capacity, maxCapacity, startIndex, count, newValue,
            // expectedExceptionType, expectedParamName

            // null replacement
            yield return new object[] { "Hello", 5, 100, 0, 0, null, typeof(ArgumentNullException), "newValue" };

            // invalid start index
            yield return new object[] { "Hello", 5, 100, -1, 0, "X", typeof(ArgumentOutOfRangeException), "startIndex" };
            yield return new object[] { "Hello", 5, 100, 6, 0, "X", typeof(ArgumentOutOfRangeException), "startIndex" };

            // invalid count
            yield return new object[] { "Hello", 5, 100, 0, -1, "X", typeof(ArgumentOutOfRangeException), "count" };

            // replacement would exceed MaxCapacity
            yield return new object[] { "Hello", 5, 5, 4, 1, "ABCDE", typeof(ArgumentOutOfRangeException), "requiredLength" };
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_Invalid_TestData))]
        public void Replace_Int32_Int32_String_Invalid(
            string value,
            int capacity,
            int maxCapacity,
            int startIndex,
            int count,
            string newValue,
            Type exceptionType,
            string paramName)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(capacity, maxCapacity);
            builder.Append(value);

            AssertExtensions.Throws(exceptionType, paramName,
                () => builder.Replace(startIndex, count, newValue));
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_Invalid_TestData))]
        public void Replace_Int32_Int32_CharSpan_Invalid(
            string value,
            int capacity,
            int maxCapacity,
            int startIndex,
            int count,
            string newValue,
            Type exceptionType,
            string paramName)
        {
            // Span overload cannot receive null.
            if (newValue is null)
                return;

            MutableTextBuffer builder = MutableTextBufferFactory(capacity, maxCapacity);
            builder.Append(value);

            AssertExtensions.Throws(exceptionType, paramName,
                () => builder.Replace(startIndex, count, newValue.AsSpan()));
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_Invalid_TestData))]
        public void Replace_Int32_Int32_StringBuilder_Invalid(
            string value,
            int capacity,
            int maxCapacity,
            int startIndex,
            int count,
            string newValue,
            Type exceptionType,
            string paramName)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(capacity, maxCapacity);
            builder.Append(value);

            StringBuilder replacement = newValue is null ? null : new StringBuilder(newValue);

            AssertExtensions.Throws(exceptionType, paramName,
                () => builder.Replace(startIndex, count, replacement));
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_Invalid_TestData))]
        public void Replace_Int32_Int32_ICharSequence_Invalid(
            string value,
            int capacity,
            int maxCapacity,
            int startIndex,
            int count,
            string newValue,
            Type exceptionType,
            string paramName)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(capacity, maxCapacity);
            builder.Append(value);

            ICharSequence replacement = newValue is null ? null : new SimpleCharSequence(newValue.AsMemory());

            AssertExtensions.Throws(exceptionType, paramName,
                () => builder.Replace(startIndex, count, replacement));
        }

        public static IEnumerable<object[]> Replace_Int32_Int32_Overlapping_TestData()
        {
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 10, 3, 0, 5, "abcdefghijabcdenopqrstuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 0, 3, 10, 5, "klmnodefghijklmnopqrstuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 0, 3, 10, 3, "klmdefghijklmnopqrstuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 10, 3, 0, 8, "abcdefghijabcdefghnopqrstuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 0, 3, 15, 8, "pqrstuvwdefghijklmnopqrstuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 10, 8, 0, 2, "abcdefghijabstuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 0, 8, 20, 2, "uvijklmnopqrstuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 0, 10, 5, 5, "fghijklmnopqrstuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 3, 2, 0, 10, "abcabcdefghijfghijklmnopqrstuvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 10, 10, 5, 10, "abcdefghijfghijklmnouvwxyz" };
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 5, 10, 10, 10, "abcdeklmnopqrstpqrstuvwxyz" };

            // Whole-buffer replacement (fast no-op)
            yield return new object[] { "abcdefghijklmnopqrstuvwxyz", 0, 26, 0, 26, "abcdefghijklmnopqrstuvwxyz" };

            // Empty spans (Overlaps() == false)
            yield return new object[] { "abcdef", 2, 3, 1, 0, "abf" };
            yield return new object[] { "abcdef", 0, 6, 2, 0, "" };
            yield return new object[] { "abcdef", 4, 2, 0, 0, "abcd" };
            yield return new object[] { "abcdef", 3, 0, 1, 0, "abcdef" };

            // Exercise array pool fallback path.
            yield return new object[] { "x012345678901234567890123456789012345678901234567890123456789012345", 66, 0, 1, 66, "x01234567890123456789012345678901234567890123456789012345678901234" + "012345678901234567890123456789012345678901234567890123456789012345" + "5" };
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_Overlapping_TestData))]
        public void Replace_Int32_Int32_CharSpan_Overlapping(
            string value,
            int startIndex,
            int count,
            int sourceIndex,
            int sourceLength,
            string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);

            ReadOnlySpan<char> source = builder.AsSpan(sourceIndex, sourceLength);

            builder.Replace(startIndex, count, source);

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(Replace_Int32_Int32_Overlapping_TestData))]
        public void Replace_Int32_Int32_ICharSequence_Overlapping(
            string value,
            int startIndex,
            int count,
            int sourceIndex,
            int sourceLength,
            string expected)
        {
            {
                MutableTextBuffer builder = MutableTextBufferFactory(value);
                ReadOnlyMemory<char> memory = builder.AsMemory(sourceIndex, sourceLength);
                ICharSequence sequence = new SpannableCharSequence(memory);
                builder.Replace(startIndex, count, sequence);
                Assert.Equal(expected, builder.ToString());
            }

            {
                MutableTextBuffer builder = MutableTextBufferFactory(value);
                ReadOnlyMemory<char> memory = builder.AsMemory(sourceIndex, sourceLength);
                ICharSequence sequence = new CopyableCharSequence(memory);
                builder.Replace(startIndex, count, sequence);
                Assert.Equal(expected, builder.ToString());
            }

            {
                MutableTextBuffer builder = MutableTextBufferFactory(value);
                ReadOnlyMemory<char> memory = builder.AsMemory(sourceIndex, sourceLength);
                ICharSequence sequence = new SpanCopyableCharSequence(memory);
                builder.Replace(startIndex, count, sequence);
                Assert.Equal(expected, builder.ToString());
            }

            {
                MutableTextBuffer builder = MutableTextBufferFactory(value);
                ReadOnlyMemory<char> memory = builder.AsMemory(sourceIndex, sourceLength);
                ICharSequence sequence = new SimpleCharSequence(memory);
                builder.Replace(startIndex, count, sequence);
                Assert.Equal(expected, builder.ToString());
            }
        }

        [Fact]
        public void Replace_Int32_Int32_ReadOnlySpan_Overlapping_SelfReplacement_NoOp()
        {
            MutableTextBuffer builder = MutableTextBufferFactory("abcdefghijklmnopqrstuvwxyz");

            builder.Replace(5, 10, builder.AsSpan(5, 10));

            Assert.Equal("abcdefghijklmnopqrstuvwxyz", builder.ToString());
        }

        [Fact]
        public void Replace_Int32_Int32_ICharSequence_Overlapping_SelfReplacement_NoOp()
        {
            MutableTextBuffer builder = MutableTextBufferFactory("abcdefghijklmnopqrstuvwxyz");

            builder.Replace(
                5,
                10,
                new SpannableCharSequence(builder.AsMemory(5, 10)));

            Assert.Equal("abcdefghijklmnopqrstuvwxyz", builder.ToString());
        }

        private sealed class ClearedTestAllocator : IArrayAllocator<char>
        {
            public bool GuaranteesClearedArrays => true;

            public char[] Allocate(int minimumLength)
            {
                return new char[minimumLength];
            }

            public void Return(char[] array)
            {
                Array.Clear(array, 0, array.Length);
            }
        }

        [Fact]
        public void Replace_Int32_Int32_CharSpan_Overlapping_StaleSpanCorruption_Regression()
        {
            // Arrange: Create a buffer with zero capacity slack to force MakeRoom reallocation
            var options = new MutableTextBufferTestOptions
            {
                Allocator = new ClearedTestAllocator()
            };

            // "SS-------------\0\0" scenario mapped to exact initial size. Note that we must call the
            // capacity overload and append the initial value later to get a specific buffer size.
            string initialValue = "SS-------------";
            MutableTextBuffer builder = MutableTextBufferFactory(capacity: initialValue.Length, options: options);
            builder.Append(initialValue);

            // Source region lies before startIndex, delta > 0 forces reallocation via MakeRoom
            // sourceOffset = 0, sourceLength = 2 ("SS"), startIndex = 15, count = 0
            ReadOnlySpan<char> source = builder.AsSpan(0, 2);

            // Act
            builder.Replace(15, 0, source);

            // Assert: Without the fix, the cleared allocator zeroes out the stale array,
            // resulting in corruption like "SS-------------\0\0".
            // With the fix (re-deriving the span after MakeRoom), it should be "SS-------------SS"
            Assert.Equal("SS-------------SS", builder.ToString());
        }


        public static IEnumerable<object[]> ReplaceAll_TestData()
        {
            yield return new object[] { "abc123def456", @"\d+", "#", "abc#def#" };
            yield return new object[] { "cat  dog\tbird", @"\s+", "_", "cat_dog_bird" };
            yield return new object[] { "a1b2c3", @"[0-9]", "x", "axbxcx" };
            yield return new object[] { "ab-12_cd", @"[^a-z]+", "X", "abXcd" };

            // Lookbehind and lookahead.
            yield return new object[] { "foobarbaz foobarx", @"(?<=foo)bar(?=baz)", "X", "fooXbaz foobarx" };

            // Zero-length match.
            yield return new object[] { "abc", @"(?=b)", "_", "a_bc" };


            // CAPTURING GROUPS

            // Literal replacement text.
            yield return new object[] { "abc123def", @"\d+", "number", "abcnumberdef" };

            // Group zero is the entire match.
            yield return new object[] { "abc123def", @"(\d+)", "[$0]", "abc[123]def" };

            // Numbered capture groups.
            yield return new object[] { "John Smith", @"(\w+) (\w+)", "$2, $1", "Smith, John" };

            // Named capture groups.
            yield return new object[] { "John Smith", @"(?<first>\w+) (?<last>\w+)", "${last}, ${first}", "Smith, John" };

            // Single-digit group references.
            yield return new object[] { "ab12cd", @"([a-z]+)(\d+)", "$1-$2", "ab-12cd" };

            // All digits following '$' form one group number.
            // Since group 12 does not exist, the entire substitution is literal.
            yield return new object[] { "abc", @"(a)(b)(c)", "$12", "$12" };

            // A numeric reference can consume multiple digits when that group exists.
            yield return new object[] { "abcdefghij", @"(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)", "$10$1", "ja" };

            // A backslash is literal; an undefined group reference remains literal.
            yield return new object[] { "abc123", @"\d+", @"\$1", @"abc\$1" };

            // Backslashes are literal, not escape sequences.
            yield return new object[] { "abc123", @"\d+", "\\", "abc\\" };

            // A backslash does not escape a dollar sign or prevent substitution.
            yield return new object[] { "abc123", @"(\d+)", @"\$1", @"abc\123" };

            // A literal dollar sign is represented by $$, not \$.
            yield return new object[] { "abc123", @"(\d+)", @"\$$1", @"abc\$1" };

            // Unmatched optional capture groups expand to empty text.
            yield return new object[] { "abc", @"(a)(b)?(c)", "$1$2$3", "abc" };

            // Repeated matches with captures.
            yield return new object[] { "a1b22c333", @"(\d+)", "[$1]", "a[1]b[22]c[333]" };

            // Empty capture groups.
            yield return new object[] { "ac", @"(a)(b*)(c)", "$1<$2>$3", "a<>c" };

            // Zero-length matches with group zero.
            yield return new object[] { "abc", @"(?=(b))", "[$0:$1]", "a[:b]bc" };

            // MUTATION DIRECTION AND BUFFER SIZE CHANGES

            // Every replacement shrinks the buffer.
            yield return new object[] { "a111b222c333", @"(\d+)", "x", "axbxcx" };

            // Every replacement expands the buffer.
            yield return new object[] { "a1b2c3", @"(\d)", "LONG", "aLONGbLONGcLONG" };

            // Mixed deltas; left-to-right mutation is safe.
            yield return new object[] { "a111b2c333", @"(\d+)", "$1", "a111b2c333" };

            // An early expansion followed by a larger contraction.
            yield return new object[] { "a1b222222c", @"(\d+)", "LONG", "aLONGbLONGc" };

            // An early contraction followed by a larger expansion.
            yield return new object[] { "a222222b1c", @"(\d+)", "LONG", "aLONGbLONGc" };

            // Alternating expansion and contraction.
            yield return new object[] { "a1b222222c3d4444444", @"(\d+)", "LONG", "aLONGbLONGcLONGdLONG" };

            // Zero-length matches insert text without consuming source characters.
            yield return new object[] { "abc", @"(?=.)", "_", "_a_b_c" };

            // Zero-length matches at the end of the input.
            yield return new object[] { "abc", @"$", "_", "abc_" };

            // EDGE CASES

            // Empty input.
            yield return new object[] { "", @"\d+", "#", "" };

            // No matches.
            yield return new object[] { "abcdef", @"\d+", "#", "abcdef" };
            yield return new object[] { "abcdef", @"\d+", "$", "abcdef" };

            // Empty replacement removes every match.
            yield return new object[] { "a1b22c333", @"\d+", "", "abc" };

            // Entire input is replaced.
            yield return new object[] { "abc", ".+", "X", "X" };

            // Entire input is removed.
            yield return new object[] { "abc", ".+", "", "" };

            // A greedy match followed by a zero-length match at the end.
            yield return new object[] { "abc", ".*", "X", "XX" };

            // A greedy match followed by a zero-length match at the end, both removed.
            yield return new object[] { "abc", ".*", "", "" };

            // Empty pattern matches at every position.
            yield return new object[] { "abc", "", "_", "_a_b_c_" };

            // A literal dollar sign.
            yield return new object[] { "abc123def", @"\d+", "$$", "abc$def" };

            // The entire match.
            yield return new object[] { "abc123def", @"\d+", "<$&>", "abc<123>def" };

            // The original input text before and after the match.
            yield return new object[] { "a1b2", @"\d", "<$`|$'>", "a<a|b2>b<a1b|>" };

            // $+ with no capturing groups produces an empty string.
            yield return new object[] { "abc123def", @"\d+", "$+", "abc123def" };

            // $+ substitutes the final capture group, not the entire match.
            yield return new object[] { "abc123def", @"(\d+)([a-z]+)", "$+", "abcdef" };

            // An unmatched final capture group makes $+ empty.
            yield return new object[] { "abc123", @"(\d+)([a-z]+)?", "$+", "abc" };

            // The entire original input.
            yield return new object[] { "a1b2", @"\d", "$_", "aa1b2ba1b2" };

            // A numbered group can be referenced with ${number}.
            yield return new object[] { "abc", @"(a)(b)(c)", "${1}1", "a1" };

            // An undefined numbered group reference remains literal.
            yield return new object[] { "abc", @"(a)(b)(c)", "$9", "$9" };

            // An undefined named group reference remains literal.
            yield return new object[] { "abc", @"(a)(b)(c)", "${missing}", "${missing}" };

            // A named group and an unnamed group use .NET group numbering.
            yield return new object[] { "John-Smith", @"(?<first>\w+)-(\w+)", "$1-${first}", "Smith-John" };

            // A repeated capture group contributes its last captured value.
            yield return new object[] { "abc", @"(\w)+", "$1", "c" };

            // A literal dollar sign followed by a group reference.
            yield return new object[] { "123", @"(\d+)", "$$$1", "$123" };
        }

        public static IEnumerable<object[]> ReplaceAll_Range_TestData()
        {
            yield return new object[] { "ab12cd34ef", @"\d+", "#", 2, 6, "ab#cd#ef" };

            // Matches crossing either range boundary are not replaced.
            yield return new object[] { "ab12cd34ef", @"\d+", "#", 3, 4, "ab12cd34ef" };

            // Lookbehind/lookahead must see the original text outside the range.
            yield return new object[] { "foobarbaz", @"(?<=foo)bar(?=baz)", "X", 3, 3, "fooXbaz" };

            yield return new object[] { "a1b2c3", @"[0-9]", "x", 0, 2, "axb2c3" };

            // No match in the selected range.
            yield return new object[] { "abc123", @"\d+", "#", 0, 3, "abc123" };


            // Replacement matching.

            // Capture references within the selected range.
            yield return new object[] { "a12b34c", @"(\d+)", "[$1]", 1, 5, "a[12]b[34]c" };

            // A match crossing the left boundary is excluded.
            yield return new object[] { "ab12cd34ef", @"(\d+)", "[$1]", 3, 5, "ab12cd[34]ef" };

            // A match crossing the right boundary is excluded.
            yield return new object[] { "ab12cd34ef", @"(\d+)", "[$1]", 2, 3, "ab[12]cd34ef" };

            // Lookbehind can capture text outside the selected range.
            yield return new object[] { "foobarbaz", @"(?<=(foo))(bar)(?=baz)", "$1-$2", 3, 3, "foofoo-barbaz" };

            // Lookahead can capture text outside the selected range without consuming it.
            yield return new object[] { "foobarbaz", @"(bar)(?=(baz))", "$1-$2", 3, 3, "foobar-bazbaz" };

            // A zero-length match at the range start is eligible.
            yield return new object[] { "abc", @"(?=(b))", "[$1]", 1, 1, "a[b]bc" };

            // A zero-length match at the range end is eligible.
            yield return new object[] { "abc", @"(?=(b))", "[$1]", 0, 2, "a[b]bc" };

            // No match in the selected range.
            yield return new object[] { "abc123def", @"(\d+)", "[$1]", 0, 3, "abc123def" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_TestData))]
        public void ReplaceAll_String(string value, string pattern, string newValue, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);

            builder.ReplaceAll(pattern, newValue);

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_TestData))]
        public void ReplaceAll_Regex(string value, string pattern, string newValue, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);
            Regex regex = new Regex(pattern);

            builder.ReplaceAll(regex, newValue);

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Range_TestData))]
        public void ReplaceAll_String_Int32_Int32(string value, string pattern, string newValue, int startIndex, int count, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);

            builder.ReplaceAll(pattern, newValue, startIndex, count);

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Range_TestData))]
        public void ReplaceAll_Regex_Int32_Int32(string value, string pattern, string newValue, int startIndex, int count, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);
            Regex regex = new Regex(pattern);

            builder.ReplaceAll(regex, newValue, startIndex, count);

            Assert.Equal(expected, builder.ToString());
        }


        public static IEnumerable<object[]> ReplaceAll_ReplaceCount_TestData()
        {
            // Zero means unlimited.
            yield return new object[] { "a1b2c3", @"[0-9]", "x", 0, "axbxcx" };

            // Replace only the first match.
            yield return new object[] { "a1b2c3", @"[0-9]", "x", 1, "axb2c3" };

            // Replace only the first two matches.
            yield return new object[] { "a1b2c3", @"[0-9]", "x", 2, "axbxc3" };

            // A count greater than the number of matches replaces all matches.
            yield return new object[] { "a1b2c3", @"[0-9]", "x", 10, "axbxcx" };

            // The limit also applies to zero-length matches.
            yield return new object[] { "abc", @"(?=.)", "_", 1, "_abc" };
            yield return new object[] { "abc", @"(?=.)", "_", 2, "_a_bc" };


            // Replacement matching.

            yield return new object[] { "a1b22c333", @"(\d+)", "[$1]", 0, "a[1]b[22]c[333]" };
            yield return new object[] { "a1b22c333", @"(\d+)", "[$1]", 1, "a[1]b22c333" };
            yield return new object[] { "a1b22c333", @"(\d+)", "[$1]", 2, "a[1]b[22]c333" };

            // Zero-length matches count toward the replacement limit.
            yield return new object[] { "abc", @"(?=(.))", "[$1]", 1, "[a]abc" };
            yield return new object[] { "abc", @"(?=(.))", "[$1]", 2, "[a]a[b]bc" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_ReplaceCount_TestData))]
        public void ReplaceAll_String_ReplaceCount(string value, string pattern, string newValue, int replaceCount, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);

            builder.ReplaceAll(pattern, newValue, replaceCount);

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_ReplaceCount_TestData))]
        public void ReplaceAll_Regex_ReplaceCount(string value, string pattern, string newValue, int replaceCount, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);
            Regex regex = new Regex(pattern);

            builder.ReplaceAll(regex, newValue, replaceCount);

            Assert.Equal(expected, builder.ToString());
        }

        public static IEnumerable<object[]> ReplaceAll_Range_ReplaceCount_TestData()
        {
            // Zero means unlimited within the selected range.
            yield return new object[] { "a1b2c3", @"[0-9]", "x", 1, 4, 0, "axbxc3" };

            // Only the first eligible match is replaced.
            yield return new object[] { "a1b2c3", @"[0-9]", "x", 1, 4, 1, "axb2c3" };

            // Only the first eligible match is replaced, even though there are
            // additional matches later in the selected range.
            yield return new object[] { "ab12cd34ef", @"\d+", "#", 2, 6, 1, "ab#cd34ef" };

            // A match crossing the left range boundary is excluded.
            // The match at index 6 is still eligible.
            yield return new object[] { "ab12cd34ef", @"\d+", "#", 3, 5, 1, "ab12cd#ef" };


            // Replacement matching.

            // Only the first two eligible matches in the selected range.
            yield return new object[] { "a1b22c333", @"(\d+)", "[$1]", 1, 6, 1, "a[1]b22c333" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Range_ReplaceCount_TestData))]
        public void ReplaceAll_String_Int32_Int32_ReplaceCount(
            string value, string pattern, string newValue,
            int startIndex, int count, int replaceCount, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);

            builder.ReplaceAll(pattern, newValue, startIndex, count, replaceCount);

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Range_ReplaceCount_TestData))]
        public void ReplaceAll_Regex_Int32_Int32_ReplaceCount(
            string value, string pattern, string newValue,
            int startIndex, int count, int replaceCount, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);
            Regex regex = new Regex(pattern);

            builder.ReplaceAll(regex, newValue, startIndex, count, replaceCount);

            Assert.Equal(expected, builder.ToString());
        }

        public static IEnumerable<object[]> ReplaceAll_Regex_RightToLeft_TestData()
        {
            // Literal replacement.
            yield return new object[] { "a12b345c", @"\d+", "#", "a#b#c" };

            // Replacement containing a group reference.
            yield return new object[] { "a12b345c", @"(\d+)", "[$1]", "a[12]b[345]c" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Regex_RightToLeft_TestData))]
        public void ReplaceAll_Regex_RightToLeft(string value, string pattern, string newValue, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);
            Regex regex = new Regex(pattern, RegexOptions.RightToLeft);

            builder.ReplaceAll(regex, newValue);

            Assert.Equal(expected, builder.ToString());
        }

        public static IEnumerable<object[]> ReplaceAll_Regex_RightToLeft_ReplaceCount_TestData()
        {
            // Replace only the rightmost match.
            yield return new object[] { "a12b345c", @"\d+", "#", 1, "a12b#c" };

            // Replacement parsing with only the rightmost match.
            yield return new object[] { "a12b345c", @"(\d+)", "[$1]", 1, "a12b[345]c" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Regex_RightToLeft_ReplaceCount_TestData))]
        public void ReplaceAll_Regex_RightToLeft_ReplaceCount(string value, string pattern, string newValue, int replaceCount, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);
            Regex regex = new Regex(pattern, RegexOptions.RightToLeft);

            builder.ReplaceAll(regex, newValue, replaceCount);

            Assert.Equal(expected, builder.ToString());
        }

        public static IEnumerable<object[]> ReplaceAll_Regex_RightToLeft_Range_TestData()
        {
            yield return new object[] { "a12b345c", @"\d+", "#", 1, 7, "a#b#c" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Regex_RightToLeft_Range_TestData))]
        public void ReplaceAll_Regex_RightToLeft_Range(string value, string pattern, string newValue, int startIndex, int count, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);
            Regex regex = new Regex(pattern, RegexOptions.RightToLeft);

            builder.ReplaceAll(regex, newValue, startIndex, count);

            Assert.Equal(expected, builder.ToString());
        }

        public static IEnumerable<object[]> ReplaceAll_Regex_RightToLeft_Range_ReplaceCount_TestData()
        {
            // Literal replacement with a range and replacement limit.
            yield return new object[] { "a12b345c", @"\d+", "#", 1, 7, 1, "a12b#c" };

            // Replacement parsing with a range and replacement limit.
            yield return new object[] { "a12b345c", @"(\d+)", "[$1]", 1, 7, 1, "a12b[345]c" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Regex_RightToLeft_Range_ReplaceCount_TestData))]
        public void ReplaceAll_Regex_RightToLeft_Range_ReplaceCount(string value, string pattern, string newValue, int startIndex, int count, int replaceCount, string expected)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(value);
            Regex regex = new Regex(pattern, RegexOptions.RightToLeft);

            builder.ReplaceAll(regex, newValue, startIndex, count, replaceCount);

            Assert.Equal(expected, builder.ToString());
        }

        [Fact]
        public void ReplaceAll_String_NegativeReplaceCount()
        {
            MutableTextBuffer builder = MutableTextBufferFactory("a1b2c3");

            Assert.Throws<ArgumentOutOfRangeException>(
                () => builder.ReplaceAll(@"[0-9]", "x", -1));
        }

        [Fact]
        public void ReplaceAll_Regex_NegativeReplaceCount()
        {
            MutableTextBuffer builder = MutableTextBufferFactory("a1b2c3");
            Regex regex = new Regex(@"[0-9]");

            Assert.Throws<ArgumentOutOfRangeException>(
                () => builder.ReplaceAll(regex, "x", -1));
        }

        [Fact]
        public void ReplaceAll_Literal_SnapshotPreservesRangeAndAliasedNewValue()
        {
            MutableTextBuffer buffer = MutableTextBufferFactory("a XYZ P a------b S b");
            ReadOnlySpan<char> newValue = buffer.AsSpan(2, 3);

            buffer.ReplaceAll("a|------|b", newValue, 8, 8);

            Assert.Equal("a XYZ P XYZXYZXYZ S b", buffer.ToString());
        }

        [Fact]
        public void ReplaceAll_WithReplacements_SnapshotPreservesRange()
        {
            MutableTextBuffer buffer = MutableTextBufferFactory("P a------b S");

            buffer.ReplaceAll(
                @"(?<g>a)|(?<s>-{6})|(?<h>b)",
                "${g}${h}XX",
                2,
                8);

            Assert.Equal("P aXXXXbXX S", buffer.ToString());
        }

        [Fact]
        public void ReplaceAll_WithReplacements_SnapshotPreservesAliasedNewValue()
        {
            MutableTextBuffer buffer = MutableTextBufferFactory("${g}${h}XX P a------b S");
            ReadOnlySpan<char> newValue = buffer.AsSpan(0, 10);

            buffer.ReplaceAll(
                @"(?<g>a)|(?<s>-{6})|(?<h>b)",
                newValue,
                13,
                8);

            Assert.Equal("${g}${h}XX P aXXXXbXX S", buffer.ToString());
        }


        public static IEnumerable<object[]> ReplaceAll_Invalid_TestData()
        {
            // value, newValue, useRegexPattern, replaceCount,
            // expectedExceptionType, expectedParamName

            // null Regex pattern
            yield return new object[] { "Hello", "X", true, 0, typeof(ArgumentNullException), "pattern" };

            // negative replaceCount
            yield return new object[] { "Hello", "X", false, -1, typeof(ArgumentOutOfRangeException), "replaceCount" };

            // replacement would exceed MaxCapacity
            yield return new object[] { "12345", "ABCDEF", false, 0, typeof(ArgumentOutOfRangeException), "requiredLength" };

            // replacement would exceed MaxCapacity (with backreference)
            yield return new object[] { "12345", "$1A", false, 0, typeof(ArgumentOutOfRangeException), "requiredLength" };
        }

        public static IEnumerable<object[]> ReplaceAll_Range_Invalid_TestData()
        {
            // value, newValue, useRegexPattern, startIndex, count, replaceCount,
            // expectedExceptionType, expectedParamName

            // null Regex pattern
            yield return new object[] { "Hello", "X", true, 0, 5, 0, typeof(ArgumentNullException), "pattern" };

            // invalid start index
            yield return new object[] { "Hello", "X", false, -1, 0, 0, typeof(ArgumentOutOfRangeException), "startIndex" };
            yield return new object[] { "Hello", "X", false, 6, 0, 0, typeof(ArgumentOutOfRangeException), "startIndex" };

            // invalid count
            yield return new object[] { "Hello", "X", false, 0, -1, 0, typeof(ArgumentOutOfRangeException), "count" };
            yield return new object[] { "Hello", "X", false, 4, 2, 0, typeof(ArgumentOutOfRangeException), "count" };

            // negative replaceCount
            yield return new object[] { "Hello", "X", false, 0, 5, -1, typeof(ArgumentOutOfRangeException), "replaceCount" };

            // replacement would exceed MaxCapacity
            yield return new object[] { "12345", "ABCDEF", false, 0, 5, 0, typeof(ArgumentOutOfRangeException), "requiredLength" };

            // replacement would exceed MaxCapacity (with backreference)
            yield return new object[] { "12345", "$1A", false, 0, 5, 0, typeof(ArgumentOutOfRangeException), "requiredLength" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Invalid_TestData))]
        public void ReplaceAll_Regex_Invalid(string value, string newValue, bool useRegexPattern, int replaceCount, Type exceptionType, string paramName)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(
                capacity: value.Length,
                maxCapacity: value.Length);

            builder.Append(value);

            Regex pattern = useRegexPattern ? null : new Regex(@"(\d+)");

            AssertExtensions.Throws(exceptionType, paramName,
                () => builder.ReplaceAll(pattern, newValue.AsSpan(), replaceCount));
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Invalid_TestData))]
        public void ReplaceAll_String_Invalid(string value, string newValue, bool useRegexPattern, int replaceCount, Type exceptionType, string paramName)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(
                capacity: value.Length,
                maxCapacity: value.Length);

            builder.Append(value);

            string pattern = useRegexPattern ? null : @"(\d+)";

            AssertExtensions.Throws(exceptionType, paramName,
                () => builder.ReplaceAll(pattern, newValue.AsSpan(), replaceCount));
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Range_Invalid_TestData))]
        public void ReplaceAll_Regex_Range_Invalid(string value, string newValue, bool useRegexPattern, int startIndex, int count, int replaceCount, Type exceptionType, string paramName)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(
                capacity: value.Length,
                maxCapacity: value.Length);

            builder.Append(value);

            Regex pattern = useRegexPattern ? null : new Regex(@"(\d+)");

            AssertExtensions.Throws(exceptionType, paramName,
                () => builder.ReplaceAll(pattern, newValue.AsSpan(), startIndex, count, replaceCount));
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Range_Invalid_TestData))]
        public void ReplaceAll_String_Range_Invalid(string value, string newValue, bool useRegexPattern, int startIndex, int count, int replaceCount, Type exceptionType, string paramName)
        {
            MutableTextBuffer builder = MutableTextBufferFactory(
                capacity: value.Length,
                maxCapacity: value.Length);

            builder.Append(value);

            string pattern = useRegexPattern ? null : @"(\d+)";

            AssertExtensions.Throws(exceptionType, paramName,
                () => builder.ReplaceAll(pattern, newValue.AsSpan(), startIndex, count, replaceCount));
        }


        // These tests confirm compatibility with the .NET Regex substitution syntax that
        // is documented at: https://learn.microsoft.com/en-us/dotnet/standard/base-types/substitutions-in-regular-expressions.
        // The tests are performed against Regex.Replace(), which generates the expected result.

        public static IEnumerable<object[]> ReplaceAll_RegexCompliance_TestData()
        {
            // Numbered group references.
            yield return new object[] { "red:123", @"(\w+):(\d+)", "$1" };
            yield return new object[] { "red:123", @"(\w+):(\d+)", "$2" };
            yield return new object[] { "red:123", @"(\w+):(\d+)", "$0" };
            yield return new object[] { "a1b2", @"([a-z])(\d)", "$2$1" };
            yield return new object[] { "a1b2", @"([a-z])(\d)", "$1$2$1" };
            yield return new object[] { "one-two", @"(\w+)-(\w+)", "$2/$1/$0" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$3$2$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$0:$1:$2:$3" };
            yield return new object[] { "x=42", @"(\w+)=(\d+)", "[$1][$2]" };
            yield return new object[] { "x=42", @"(\w+)=(\d+)", "$2$2$1$1" };
            yield return new object[] { "a1b22", @"([a-z])(\d+)", "$2-$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$1$2$3$0" };

            // Braced numeric group references.
            yield return new object[] { "abc", @"(a)(b)(c)", "${1}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${2}${1}${3}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${0}-${1}-${2}-${3}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${1}1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${2}2" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${3}3" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${01}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${0001}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${00}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${000}" };

            // Multi-digit numbered group references and greedy digit consumption.
            yield return new object[] { "abcdefghij", @"(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)", "$10" };
            yield return new object[] { "abcdefghij", @"(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)", "$1$10" };
            yield return new object[] { "abcdefghij", @"(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)", "$10$1" };
            yield return new object[] { "abcdefghij", @"(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)", "${10}" };
            yield return new object[] { "abcdefghijkl", @"(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)(k)(l)", "$11$12" };
            yield return new object[] { "abcdefghijkl", @"(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)(k)(l)", "${11}${12}" };
            yield return new object[] { "abcdefghijkl", @"(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)(k)(l)", "$12$1" };
            yield return new object[] { "abcdefghijkl", @"(a)(b)(c)(d)(e)(f)(g)(h)(i)(j)(k)(l)", "$1${12}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$123" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$0001" };

            // Numbered group references with adjacent literal characters.
            yield return new object[] { "abc", @"(a)(b)(c)", "$1x" };
            yield return new object[] { "abc", @"(a)(b)(c)", "x$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$1_x" };
            yield return new object[] { "abc", @"(a)(b)(c)", "[$1]" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$1-$2-$3!" };
            yield return new object[] { "abc", @"(a)(b)(c)", "before$1middle$2after$3" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$1${2}3" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${1}23" };

            // Named group references.
            yield return new object[] { "John Smith", @"(?<first>\w+) (?<last>\w+)", "${first}" };
            yield return new object[] { "John Smith", @"(?<first>\w+) (?<last>\w+)", "${last}" };
            yield return new object[] { "John Smith", @"(?<first>\w+) (?<last>\w+)", "${last}, ${first}" };
            yield return new object[] { "John Smith", @"(?<first>\w+) (?<last>\w+)", "${first}${last}" };
            yield return new object[] { "a=1;b=2", @"(?<key>[a-z])=(?<value>\d)", "${key}:${value}" };
            yield return new object[] { "a=1;b=2", @"(?<key>[a-z])=(?<value>\d)", "${value}${key}" };
            yield return new object[] { "abc", @"(?<part_1>a)(?<part_2>b)(?<part_3>c)", "${part_3}${part_1}${part_2}" };
            yield return new object[] { "abc", @"(?<UPPER>a)(?<lower>b)(?<mixed>c)", "${UPPER}-${lower}-${mixed}" };
            yield return new object[] { "abc", @"(?<first>a)(?<second>b)(?<third>c)", "${first}${second}${third}${first}" };
            yield return new object[] { "abc", @"(?<first>a)(?<second>b)(?<third>c)", "${third}${second}${first}" };

            // Numbering when named and unnamed groups are mixed.
            // .NET numbers unnamed groups first, then named groups.
            yield return new object[] { "ABC", @"(?<namedA>A)(B)(?<namedC>C)", "$1-$2-$3" };
            yield return new object[] { "ABC", @"(?<namedA>A)(B)(?<namedC>C)", "${namedA}-${namedC}" };
            yield return new object[] { "ABC", @"(?<namedA>A)(B)(?<namedC>C)", "$1-${namedA}-$2-${namedC}" };
            yield return new object[] { "ABC", @"(A)(?<namedB>B)(C)", "$1-$2-$3" };
            yield return new object[] { "ABC", @"(A)(?<namedB>B)(C)", "${namedB}-$1-$2-$3" };
            yield return new object[] { "ABC", @"(?<namedA>A)(?<namedB>B)(C)", "$1-$2-$3" };
            yield return new object[] { "ABC", @"(?<namedA>A)(?<namedB>B)(C)", "${namedA}-${namedB}-$1" };
            yield return new object[] { "ABC", @"(A)(?<namedB>B)(?<namedC>C)", "$1-$2-$3" };
            yield return new object[] { "ABC", @"(A)(?<namedB>B)(?<namedC>C)", "${namedB}-${namedC}-$1" };
            yield return new object[] { "ABC", @"(?<namedA>A)(B)(C)", "$1-$2-${namedA}" };

            // Undefined and invalid numbered references remain literal.
            yield return new object[] { "abc", @"(a)(b)(c)", "$4" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$9" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$99" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$123" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${4}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${99}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${missing}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${not_a_group}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$4-$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${missing}-$1" };

            // $$ - literal dollar sign.
            yield return new object[] { "abc", @"(a)(b)(c)", "$$" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$$$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$$-$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$1-$$" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$$$$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$$${1}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "cost:$$$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$$${2}$$" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$1$$$2" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$$$0$$" };

            // $& - entire match.
            yield return new object[] { "abc123def", @"(\d+)", "[$&]" };
            yield return new object[] { "abc123def", @"(\d+)", "$&-$1" };
            yield return new object[] { "abc123def", @"(\d+)", "$1-$&" };
            yield return new object[] { "a1b22c333", @"(\d+)", "<$&:$1>" };
            yield return new object[] { "one two three", @"(\w+)", "[$&]" };
            yield return new object[] { "one two three", @"(\w+)", "$&$&" };
            yield return new object[] { "abc", @"(b)", "left$&right" };
            yield return new object[] { "abc", @"(b)", "$0|$&|$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$&$1$2$3" };
            yield return new object[] { "a1b2", @"(\d)", "[$&][$&]" };

            // $` and $' - original input text before and after each match.
            yield return new object[] { "aa1bb2cc", @"(\d)", "<$`>" };
            yield return new object[] { "aa1bb2cc", @"(\d)", "<$'>" };
            yield return new object[] { "aa1bb2cc", @"(\d)", "<$`|$'>" };
            yield return new object[] { "aa11bb22cc", @"(\d+)", "$`-$1" };
            yield return new object[] { "aa11bb22cc", @"(\d+)", "$1-$'" };
            yield return new object[] { "a1b2c3", @"(\d)", "$`[$1]$'" };
            yield return new object[] { "a1b2c3", @"(\d)", "$`$`" };
            yield return new object[] { "a1b2c3", @"(\d)", "$'$'" };
            yield return new object[] { "abc123def", @"(\d+)", "prefix:$` match:$1 suffix:$'" };
            yield return new object[] { "abc123def456ghi", @"(\d+)", "$`<$1>$'" };

            // $+ - last captured group.
            yield return new object[] { "one-two", @"(\w+)-(\w+)", "$+" };
            yield return new object[] { "one-two-three", @"(\w+)-(\w+)-(\w+)", "$+" };
            yield return new object[] { "a1b22", @"([a-z])(\d+)", "$+" };
            yield return new object[] { "a1b22", @"([a-z])(\d+)", "$1$+" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$+" };
            yield return new object[] { "ac", @"(a)(b*)(c)", "$+" };
            yield return new object[] { "ac", @"(a)(b)?(c)", "$+" };
            yield return new object[] { "ab", @"(a)(b)(c)?", "$+" };
            yield return new object[] { "ABC", @"(?<namedA>A)(B)(?<namedC>C)", "$+" };
            yield return new object[] { "ABC", @"(?<namedA>A)(B)(?<namedC>C)", "$1-$+" };

            // $_ - entire original input.
            yield return new object[] { "a1b2", @"(\d)", "$_" };
            yield return new object[] { "a1b2", @"(\d)", "[$1|$_]" };
            yield return new object[] { "abc123def", @"(\d+)", "$_$1" };
            yield return new object[] { "abc123def", @"(\d+)", "$1$_" };
            yield return new object[] { "a1b2c3", @"(\d)", "<$_>" };
            yield return new object[] { "a1b2c3", @"(\d)", "$_$`" };
            yield return new object[] { "a1b2c3", @"(\d)", "$'$$_" };
            yield return new object[] { "one two", @"(\w+)", "${1}:$_" };
            yield return new object[] { "one two", @"(\w+)", "$_[$1]" };
            yield return new object[] { "x=1;y=2", @"(\d)", "$_$1" };

            // Unrecognized and incomplete substitution sequences.
            yield return new object[] { "abc", @"(a)(b)(c)", "$x" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$z$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$-$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$ $1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$:$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$$1$" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${1x}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${}" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${missing" };
            yield return new object[] { "abc", @"(a)(b)(c)", "${missing}-$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$x${1}$y" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$!$@#$1" };

            // Backslashes are literal in replacement patterns.
            yield return new object[] { "abc", @"(a)(b)(c)", @"\n$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", @"\t$2" };
            yield return new object[] { "abc", @"(a)(b)(c)", @"\r\n$3" };
            yield return new object[] { "abc", @"(a)(b)(c)", @"\\$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", @"\u0041$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", @"\x41$2" };
            yield return new object[] { "abc", @"(a)(b)(c)", @"\d$3" };
            yield return new object[] { "abc", @"(a)(b)(c)", @"\$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", @"\\$$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", @"\q${2}" };

            // Combined substitutions and multiple matches.
            yield return new object[] { "a1b22c333", @"(\d+)", "$&[$1]$$" };
            yield return new object[] { "a1b22c333", @"(\d+)", "$`<$1>$'" };
            yield return new object[] { "a1b22c333", @"(\d+)", "$_:$1:$+" };
            yield return new object[] { "a1b22c333", @"([a-z])(\d+)", "$2-$1-$0" };
            yield return new object[] { "a1b22c333", @"([a-z])(\d+)", "$$${2}$$" };
            yield return new object[] { "a1b22c333", @"(?<letter>[a-z])(?<digits>\d+)", "${letter}:${digits}:$&" };
            yield return new object[] { "a1b22c333", @"(?<letter>[a-z])(?<digits>\d+)", "$_${letter}${digits}" };
            yield return new object[] { "a1b22c333", @"(?<letter>[a-z])(?<digits>\d+)", "$`-${letter}-$'-" };
            yield return new object[] { "x=1;y=22;z=333", @"(?<key>[a-z])=(?<value>\d+)", "${key}[$&]${value}" };
            yield return new object[] { "x=1;y=22;z=333", @"(?<key>[a-z])=(?<value>\d+)", "$$${key}=$${value}" };

            // Multiple numbered groups in different orders.
            yield return new object[] { "abc", @"(a)(b)(c)", "$3$2$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$2$3$1$2" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$1-$3-$2-$1" };
            yield return new object[] { "abc", @"(a)(b)(c)", "$0:$3:$2:$1:$0" };

            // Multiple named groups in different orders.
            yield return new object[] { "ABC", @"(?<first>A)(?<second>B)(?<third>C)", "${third}${second}${first}" };
            yield return new object[] { "ABC", @"(?<first>A)(?<second>B)(?<third>C)", "${second}-${first}-${third}-${second}" };
            yield return new object[] { "ABC", @"(?<first>A)(?<second>B)(?<third>C)", "$3-$1-$2-$3" };

            // Mixed named and unnamed groups.
            // .NET numbers unnamed groups first, followed by named groups.
            yield return new object[] { "ABCD", @"(?<namedA>A)(B)(?<namedC>C)(D)", "$4$1$3$2" };
            yield return new object[] { "ABCD", @"(?<namedA>A)(B)(?<namedC>C)(D)", "${namedC}${namedA}$2$1" };
            yield return new object[] { "ABCD", @"(?<namedA>A)(B)(?<namedC>C)(D)", "$1-${namedC}-$2-${namedA}" };

            // Named groups declared in an order different from the desired replacement order.
            yield return new object[] { "ABC", @"(?<third>C)(?<first>A)(?<second>B)", "${first}${second}${third}" };
            yield return new object[] { "ABCD", @"(?<last>D)(B)(?<first>A)(C)", "${first}${last}${2}${1}" };
            yield return new object[] { "ABCD", @"(?<fourth>D)(?<second>B)(?<third>C)(?<first>A)", "${first}${second}${third}${fourth}" };

            // $+ with mixed named and unnamed groups.
            yield return new object[] { "ABCD", @"(?<namedA>A)(B)(?<namedC>C)(D)", "$+" };
            yield return new object[] { "ABC", @"(?<third>C)(?<first>A)(?<second>B)", "$+-$1-${first}" };

            // Repeated and optional groups combined with other substitutions.
            yield return new object[] { "abc", @"(?<letter>[a-z])+", "${letter}-$1-$0" };
            yield return new object[] { "ac", @"(a)(b*)(c)", "$3-$2-$1-$0" };
            yield return new object[] { "abc", @"(a)(b)?(c)", "$3-$2-$1-$+" };

            // Regression cases from the PR. These belong in the standard suite,
            // without RegexOptions.RightToLeft.
            yield return new object[] { "a-bbb", @"(a)|(bbb)", "$2$2" };
            yield return new object[] { "ab-cccc", @"(ab)|(c+)", "$2$2" };

            // An escaped dollar sign does not begin a group reference.
            yield return new object[] { "abc", @"(a)(b)(c)", "$$9999999999" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_RegexCompliance_TestData))]
        public void ReplaceAll_String_RegexCompliance(string value, string pattern, string replacement)
        {
            string expected = Regex.Replace(value, pattern, replacement);

            MutableTextBuffer builder = MutableTextBufferFactory(value);
            builder.ReplaceAll(pattern, replacement);

            Assert.Equal(expected, builder.ToString());
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_RegexCompliance_TestData))]
        public void ReplaceAll_Regex_RegexCompliance(string value, string pattern, string replacement)
        {
            Regex regex = new Regex(pattern);
            string expected = regex.Replace(value, replacement);

            MutableTextBuffer builder = MutableTextBufferFactory(value);
            builder.ReplaceAll(regex, replacement);

            Assert.Equal(expected, builder.ToString());
        }

        public static IEnumerable<object[]> ReplaceAll_Regex_RightToLeft_Compliance_TestData()
        {
            // Numbered and named groups.
            yield return new object[] { "aa1bb22cc333", @"(\d+)", "[$1]" };
            yield return new object[] { "ab12cd34ef", @"([a-z]+)(\d+)", "$2:$1" };
            yield return new object[] { "one-two-three", @"(\w+)", "${1}" };
            yield return new object[] { "one-two-three", @"(?<word>\w+)", "${word}" };
            yield return new object[] { "a1b22c333", @"(?<letter>[a-z])(?<digits>\d+)", "${digits}-${letter}" };

            // Multiple references and adjacent substitutions.
            yield return new object[] { "a1b22c333", @"([a-z])(\d+)", "$2$1$0" };
            yield return new object[] { "a1b22c333", @"([a-z])(\d+)", "$1$2$1$2" };
            yield return new object[] { "a1b22c333", @"([a-z])(\d+)", "$$${2}$$" };

            // Entire match and original input context.
            yield return new object[] { "aa1bb22cc333", @"(\d+)", "<$&>" };
            yield return new object[] { "aa1bb22cc333", @"(\d+)", "$`[$1]$'" };
            yield return new object[] { "aa1bb22cc333", @"(\d+)", "$1|$`|$'" };
            yield return new object[] { "aa1bb22cc333", @"(\d+)", "$_" };

            // Last captured group.
            yield return new object[] { "a1b22c333", @"([a-z])(\d+)", "$+" };
            yield return new object[] { "one-two-three", @"(\w+)-(\w+)", "$+" };
            yield return new object[] { "ABC", @"(?<namedA>A)(B)(?<namedC>C)", "$+" };

            // Unmatched and empty captures.
            yield return new object[] { "a1b22c", @"([a-z])(\d+)([a-z])?", "$1-$2-$3-$+" };
            yield return new object[] { "ac", @"(a)(b*)(c)", "$1<$2>$3-$+" };

            // Zero-length matches and captures.
            yield return new object[] { "abc", @"(?=(\w))", "[$0:$1]" };
            yield return new object[] { "abc", @"(?=(\w))", "$`<$1>$'" };

            // Undefined references and malformed substitutions.
            yield return new object[] { "a1b22c333", @"(\d+)", "$9-$1-${missing}" };
            yield return new object[] { "a1b22c333", @"(\d+)", "${1x}-$1" };

            // Regression tests
            yield return new object[] { "abc", @"b", "[$+]" };
            yield return new object[] { "abc", @"(b)", "[${a$1}]" };

            yield return new object[] { "a-bbb", @"(a)|(bbb)", "$2$2" };
            yield return new object[] { "ab-cccc", @"(ab)|(c+)", "$2$2" };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Regex_RightToLeft_Compliance_TestData))]
        public void ReplaceAll_Regex_RightToLeft_RegexCompliance(string value, string pattern, string replacement)
        {
            Regex regex = new Regex(pattern, RegexOptions.RightToLeft);
            string expected = regex.Replace(value, replacement);

            MutableTextBuffer builder = MutableTextBufferFactory(value);
            builder.ReplaceAll(regex, replacement);

            Assert.Equal(expected, builder.ToString());
        }

        [Fact]
        public void ReplaceAll_Regex_ECMAScript_Compliance_Regression()
        {
            string value = "abc";
            string pattern = @"(b)";
            string replacement = "[$10]";
            Regex regex = new Regex(pattern, RegexOptions.ECMAScript);
            string expected = regex.Replace(value, replacement);
            MutableTextBuffer builder = MutableTextBufferFactory(value);
            builder.ReplaceAll(regex, replacement);
            Assert.Equal(expected, builder.ToString());
        }

        [Fact]
        public void ReplaceAll_Regex_OverflowingGroupNumber_Throws()
        {
            MutableTextBuffer builder = MutableTextBufferFactory("abc");

            Assert.ThrowsAny<ArgumentException>(() =>
                builder.ReplaceAll(new Regex(@"(abc)"), "$9999999999"));
        }

        [Fact]
        public void ReplaceAll_Regex_EscapedOverflowingGroupNumber_IsLiteral()
        {
            MutableTextBuffer builder = MutableTextBufferFactory("abc");

            builder.ReplaceAll(new Regex("(b)"), "$${9999999999}");

            Assert.Equal("a${9999999999}c", builder.ToString());
        }

        [Fact]
        public void ReplaceAll_Regex_ECMAScript_OverflowingGroupNumber_Throws()
        {
            MutableTextBuffer builder = MutableTextBufferFactory("abc");

            Assert.ThrowsAny<ArgumentException>(() =>
                builder.ReplaceAll(new Regex(@"(abc)", RegexOptions.ECMAScript), "$9999999999"));
        }

        [Fact]
        public void ReplaceAll_Regex_OverflowingGroupNumber_NoMatches_Throws()
        {
            MutableTextBuffer builder = MutableTextBufferFactory("abc");

            Assert.ThrowsAny<ArgumentException>(() =>
                builder.ReplaceAll(new Regex(@"(xyz)"), "$9999999999"));
        }

        public static IEnumerable<object[]> ReplaceAll_RegexOptions_Compliance_TestData()
        {
            // IgnoreCase.
            yield return new object[] { "ABC abc", @"abc", "[$&]", RegexOptions.IgnoreCase };

            // Multiline.
            yield return new object[] { "first\nsecond\nthird", @"^(\w+)$", "[$1]", RegexOptions.Multiline };

            // Singleline.
            yield return new object[] { "first\nsecond", @"first.second", "[$&]", RegexOptions.Singleline };

            // ExplicitCapture changes which groups receive numbers.
            yield return new object[] { "ab", @"(?<named>a)(b)", "$1-${named}", RegexOptions.ExplicitCapture };

            // IgnorePatternWhitespace.
            yield return new object[] { "aa bb", @"(?<left> a+ ) \s+ (?<right> b+ )", "${right}-${left}", RegexOptions.IgnorePatternWhitespace };

            // Compiled.
            yield return new object[] { "a1b22", @"(?<letter>[a-z])(?<digits>\d+)", "${digits}-${letter}", RegexOptions.Compiled };

            // Combinations of ordinary options.
            yield return new object[] { "ABC\nDEF", @"^([a-z]+)$", "[$1]", RegexOptions.IgnoreCase | RegexOptions.Multiline };

            yield return new object[] { "a\nb", @"^a.*b$", "[$&]", RegexOptions.Multiline | RegexOptions.Singleline };

            yield return new object[] { "aa bb", @"(?<left> a+ ) \s+ (?<right> b+ )", "${right}-${left}-$0", RegexOptions.IgnorePatternWhitespace | RegexOptions.ExplicitCapture | RegexOptions.Compiled };

            yield return new object[] { "ABC\nDEF", @"^([a-z]+)$", "$1-$0", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Singleline | RegexOptions.Compiled };

            // ECMAScript by itself.
            // ECMAScript uses ASCII-oriented character classes.
            yield return new object[] { "\u0661 2", @"\d+", "[$&]", RegexOptions.ECMAScript };

            // ECMAScript with IgnoreCase.
            yield return new object[] { "ABC", @"([a-z]+)", "${1}-$1", RegexOptions.ECMAScript | RegexOptions.IgnoreCase };

            // ECMAScript with Multiline.
            yield return new object[] { "abc\né\nxyz", @"^(\w+)$", "[$1]", RegexOptions.ECMAScript | RegexOptions.Multiline };

            // ECMAScript with Compiled.
            yield return new object[] { "b", @"(b)", "$10", RegexOptions.ECMAScript | RegexOptions.Compiled };

            // ECMAScript with IgnoreCase and Multiline.
            yield return new object[] { "ABC\nDEF", @"^([a-z]+)$", "$1-$10", RegexOptions.ECMAScript | RegexOptions.IgnoreCase | RegexOptions.Multiline };

            // ECMAScript with IgnoreCase and Compiled.
            yield return new object[] { "ABC", @"([a-z]+)", "$1-$10", RegexOptions.ECMAScript | RegexOptions.IgnoreCase | RegexOptions.Compiled };

            // ECMAScript with Multiline and Compiled.
            yield return new object[] { "abc\nxyz", @"^(\w+)$", "$1-$10", RegexOptions.ECMAScript | RegexOptions.Multiline | RegexOptions.Compiled };

            // All valid ECMAScript options together.
            yield return new object[] { "ABC\nDEF", @"^([a-z]+)$", "$1-$10", RegexOptions.ECMAScript | RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Compiled };

#if NET7_0_OR_GREATER
            // NonBacktracking.
            yield return new object[] { "a1b22", @"(?<letter>[a-z])(?<digits>\d+)", "${digits}-${letter}-$0", RegexOptions.NonBacktracking };
#endif
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_RegexOptions_Compliance_TestData))]
        public void ReplaceAll_Regex_RegexOptions_Compliance(string value, string pattern, string replacement, RegexOptions options)
        {
            Regex regex = new Regex(pattern, options);
            string expected = regex.Replace(value, replacement);

            MutableTextBuffer builder = MutableTextBufferFactory(value);
            builder.ReplaceAll(regex, replacement);

            Assert.Equal(expected, builder.ToString());
        }

        [Fact]
        public void ReplaceAll_Regex_CultureInvariant_Compliance()
        {
            using var cultureChange = new ThreadCultureChange(CultureInfo.GetCultureInfo("tr-TR"));

            // Turkish case-insensitive matching does not treat "i" and "I" as equivalent.
            Regex cultureSensitiveRegex = new Regex("i", RegexOptions.IgnoreCase);
            string cultureSensitiveExpected = cultureSensitiveRegex.Replace("I", "X");

            MutableTextBuffer cultureSensitiveBuilder = MutableTextBufferFactory("I");
            cultureSensitiveBuilder.ReplaceAll(cultureSensitiveRegex, "X");

            Assert.Equal(cultureSensitiveExpected, cultureSensitiveBuilder.ToString());

            // Invariant case-insensitive matching does treat "i" and "I" as equivalent.
            Regex invariantRegex = new Regex(
                "i",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            string invariantExpected = invariantRegex.Replace("I", "X");

            MutableTextBuffer invariantBuilder = MutableTextBufferFactory("I");
            invariantBuilder.ReplaceAll(invariantRegex, "X");

            Assert.Equal(invariantExpected, invariantBuilder.ToString());
        }

        public static IEnumerable<object[]> ReplaceAll_Regex_InvalidReplacement_TestData()
        {
            // Matching input, ordinary mode.
            yield return new object[] { "abc", @"(abc)", "$9999999999", RegexOptions.None };

            // Matching input, ECMAScript mode.
            yield return new object[] { "abc", @"(abc)", "$9999999999", RegexOptions.ECMAScript };

            // Matching input, ECMAScript with valid additional options.
            yield return new object[] { "ABC", @"(ABC)", "$9999999999", RegexOptions.ECMAScript | RegexOptions.IgnoreCase | RegexOptions.Compiled };

            // No matches, ordinary mode.
            yield return new object[] { "abc", @"(xyz)", "$9999999999", RegexOptions.None };

            // No matches, ECMAScript mode.
            yield return new object[] { "abc", @"(xyz)", "$9999999999", RegexOptions.ECMAScript };

            // Overflow just beyond Int32.MaxValue.
            yield return new object[] { "abc", @"(abc)", "$2147483648", RegexOptions.None };

            yield return new object[] { "abc", "(a)(b)(c)", "${9999999999}", RegexOptions.None };
            yield return new object[] { "abc", "(xyz)", "${9999999999}", RegexOptions.None };
        }

        [Theory]
        [MemberData(nameof(ReplaceAll_Regex_InvalidReplacement_TestData))]
        public void ReplaceAll_Regex_InvalidReplacement_RegexCompliance(string value, string pattern, string replacement, RegexOptions options)
        {
            ArgumentException expected = Assert.ThrowsAny<ArgumentException>(() =>
                Regex.Replace(value, pattern, replacement, options));

            Regex regex = new Regex(pattern, options);
            MutableTextBuffer builder = MutableTextBufferFactory(value);

            ArgumentException actual = Assert.ThrowsAny<ArgumentException>(() =>
                builder.ReplaceAll(regex, replacement));

            Assert.Equal(expected.GetType(), actual.GetType());
            Assert.Equal(expected.Message, actual.Message);
        }

        [Fact]
        public void ReplaceAll_Regex_InvalidReplacement_NoEligibleMatches_Throws()
        {
            string value = "abc";
            string pattern = @"(abc)";
            string replacement = "$9999999999";

            ArgumentException expected = Assert.ThrowsAny<ArgumentException>(() =>
                Regex.Replace(value, pattern, replacement));

            MutableTextBuffer builder = MutableTextBufferFactory(value);
            Regex regex = new Regex(pattern);

            ArgumentException actual = Assert.ThrowsAny<ArgumentException>(() =>
                builder.ReplaceAll(regex, replacement, 1, 2));

            Assert.Equal(expected.GetType(), actual.GetType());
            Assert.Equal(expected.Message, actual.Message);
        }
    }
}
