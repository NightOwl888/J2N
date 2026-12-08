// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using J2N.CodeGeneration;
using J2N.Collections.Generic;
using System;
using System.Buffers;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace J2N.Text
{
    internal partial class MutableTextBuffer
    {
        #region Replace (BCL overloads)

        /// <summary>
        /// Replaces all occurrences of a specified string in this instance with another specified string.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, string, string?)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(string oldValue, string? newValue)
        {
            if (oldValue is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.oldValue);
            if (oldValue == string.Empty)
                ThrowHelper.ThrowArgumentException(ExceptionResource.Arg_EmptySpan, ExceptionArgument.oldValue);

            ReplaceCore(oldValue, newValue, 0, Length);
        }

        /// <summary>
        /// Replaces all occurrences of a specified span in this instance with another specified span.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, ReadOnlySpan{char}, ReadOnlySpan{char})"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(ReadOnlySpan<char> oldValue, ReadOnlySpan<char> newValue)
        {
            if (oldValue.IsEmpty)
                ThrowHelper.ThrowArgumentException(ExceptionResource.Arg_EmptySpan, ExceptionArgument.oldValue);

            ReplaceCore(oldValue, newValue, 0, Length);
        }

        /// <summary>
        /// Replaces, within a substring of this instance, all occurrences of a specified string with another specified string.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, string, string?, int, int)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(string oldValue, string? newValue, int startIndex, int count)
        {
            if (oldValue is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.oldValue);

            int currentLength = Length;
            if ((uint)startIndex > (uint)currentLength)
                ThrowHelper.ThrowStartIndexArgumentOutOfRange_ArgumentOutOfRange_IndexMustBeLessOrEqual(startIndex);
            if (count < 0 || startIndex > currentLength - count)
                ThrowHelper.ThrowArgumentOutOfRangeException(count, ExceptionArgument.count, ExceptionResource.ArgumentOutOfRange_IndexMustBeLessOrEqual);
            if (oldValue == string.Empty)
                ThrowHelper.ThrowArgumentException(ExceptionResource.Arg_EmptySpan, ExceptionArgument.oldValue);

            ReplaceCore(oldValue, newValue, startIndex, count);
        }

        /// <summary>
        /// Replaces all instances of one read-only character span with another in a substring of this builder.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, ReadOnlySpan{char}, ReadOnlySpan{char}, int, int)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(ReadOnlySpan<char> oldValue, ReadOnlySpan<char> newValue, int startIndex, int count)
        {
            int currentLength = Length;
            if ((uint)startIndex > (uint)currentLength)
                ThrowHelper.ThrowStartIndexArgumentOutOfRange_ArgumentOutOfRange_IndexMustBeLessOrEqual(startIndex);
            if (count < 0 || startIndex > currentLength - count)
                ThrowHelper.ThrowArgumentOutOfRangeException(count, ExceptionArgument.count, ExceptionResource.ArgumentOutOfRange_IndexMustBeLessOrEqual);
            if (oldValue.IsEmpty)
                ThrowHelper.ThrowArgumentException(ExceptionResource.Arg_EmptySpan, ExceptionArgument.oldValue);

            ReplaceCore(oldValue, newValue, startIndex, count);
        }

        private void ReplaceCore(ReadOnlySpan<char> oldValue, ReadOnlySpan<char> newValue, int startIndex, int count)
        {
            Debug.Assert((uint)startIndex <= (uint)Length);
            Debug.Assert(count >= 0);
            Debug.Assert(startIndex <= Length - count);
            Debug.Assert(!oldValue.IsEmpty);

            var replacements = new ValueListBuilder<int>(stackalloc int[32]);

            try
            {
                FindMatches(ref replacements, m_Chars.AsSpan(0, m_Position), oldValue, startIndex, count);

                if (replacements.Length == 0)
                    return;

                // We calculate delta rather than loop, since we know that oldValue.Length doesn't vary
                int deltaPerMatch = newValue.Length - oldValue.Length;

                long longDelta = (long)deltaPerMatch * replacements.Length;
                int delta = (int)longDelta;

                if (delta != longDelta)
                    throw new OutOfMemoryException();

                ReplaceMatches(ref replacements, delta, oldValue.Length, newValue, startIndex, count);
            }
            finally
            {
                replacements.Dispose();
            }
        }

        private static void FindMatches(ref ValueListBuilder<int> replacements, scoped ReadOnlySpan<char> source, scoped ReadOnlySpan<char> oldValue, int startIndex, int count)
        {
            Debug.Assert((uint)startIndex <= (uint)source.Length);
            Debug.Assert(count >= 0);
            Debug.Assert(startIndex <= source.Length - count);
            Debug.Assert(!oldValue.IsEmpty);

            int searchStart = startIndex;
            int searchEnd = startIndex + count; // Safe: validated above that startIndex + count <= currentLength.

            while (searchStart <= searchEnd - oldValue.Length)
            {
                int found = source.Slice(searchStart, searchEnd - searchStart).IndexOf(oldValue);

                if (found < 0)
                    break;

                found += searchStart;
                replacements.Append(found);
                searchStart = found + oldValue.Length;
            }
        }

        private void ReplaceMatches(ref ValueListBuilder<int> replacements, int delta, int oldValueLength, ReadOnlySpan<char> newValue, int startIndex, int count)
        {
            Debug.Assert((uint)startIndex <= (uint)Length);
            Debug.Assert(count >= 0);
            Debug.Assert(startIndex <= Length - count);

            if ((uint)delta + (uint)m_Position <= (uint)m_Chars.Length)
            {
                if (newValue.Overlaps(m_Chars))
                {
                    ReplaceMatchesOverlapping(ref replacements, delta, oldValueLength, newValue, startIndex, count);
                    return;
                }

                ReplaceMatchesCore(ref replacements, delta, oldValueLength, newValue, startIndex, count);
            }
            else
            {
                ReplaceMatchesWithExpansion(ref replacements, delta, oldValueLength, newValue, startIndex, count);
            }
        }

        private void ReplaceMatchesCore(scoped ref ValueListBuilder<int> replacements, int delta, int oldValueLength, scoped ReadOnlySpan<char> newValue, int startIndex, int count)
        {
            Debug.Assert((uint)(m_Position + delta) <= (uint)m_Chars.Length);

            int originalLength = m_Position;
            int finalLength = originalLength + delta;

            if (delta < 0)
            {
                ReplaceMatchesLeftToRight(m_Chars, m_Chars, ref replacements, oldValueLength, newValue, originalLength, startIndex, count);
            }
            else
            {
                ReplaceMatchesRightToLeft(m_Chars, m_Chars, ref replacements, oldValueLength, newValue, originalLength, finalLength, startIndex, count, delta);
            }

            m_Position = finalLength;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ReplaceMatchesOverlapping(ref ValueListBuilder<int> replacements, int delta, int oldValueLength, ReadOnlySpan<char> newValue, int startIndex, int count)
        {
            char[]? buffer = null;

            try
            {
                Span<char> temp = newValue.Length <= CharStackBufferSize
                    ? stackalloc char[newValue.Length]
                    : (buffer = LocalArrayPool.Instance.Rent(newValue.Length)).AsSpan(0, newValue.Length);

                newValue.CopyTo(temp);

                ReplaceMatchesCore(ref replacements, delta, oldValueLength, temp, startIndex, count);
            }
            finally
            {
                if (buffer is not null)
                    LocalArrayPool.Instance.Return(buffer);
            }
        }

        private void ReplaceMatchesWithExpansion(ref ValueListBuilder<int> replacements, int delta, int oldValueLength, ReadOnlySpan<char> newValue, int startIndex, int count)
        {
            Debug.Assert((uint)delta + (uint)m_Position > (uint)m_Chars.Length);

            int originalLength = m_Position;
            int finalLength = originalLength + delta;

            if ((uint)finalLength > (uint)m_MaxCapacity)
            {
                ThrowHelper.ThrowArgumentOutOfRangeException(ExceptionArgument.requiredLength, ExceptionResource.ArgumentOutOfRange_SmallCapacity);
            }

            char[] oldArray = m_Chars;
            char[] newArray = allocator.Allocate(CalculateNewArrayLength(delta));

            ReadOnlySpan<char> source = oldArray;
            Span<char> destination = newArray;

            //
            // Copy prefix before replacement range.
            //
            if (startIndex > 0)
            {
                source.Slice(0, startIndex)
                    .CopyTo(destination);
            }

            ReplaceMatchesLeftToRight(source, destination, ref replacements, oldValueLength, newValue, originalLength, startIndex, count);

            m_Chars = newArray;
            m_Position = finalLength;
            allocator.Return(oldArray);
        }

        private static void ReplaceMatchesLeftToRight(scoped ReadOnlySpan<char> source, scoped Span<char> destination,
            scoped ref ValueListBuilder<int> replacements, int oldValueLength, scoped ReadOnlySpan<char> newValue,
            int originalLength, int startIndex, int count)
        {
            Debug.Assert(startIndex >= 0);
            Debug.Assert(count >= 0);
            Debug.Assert((uint)startIndex + (uint)count <= (uint)originalLength);

            int sourceIndex = startIndex;
            int destinationIndex = startIndex;

            //
            // Replay replacements from left to right.
            //
            for (int i = 0; i < replacements.Length; i++)
            {
                int match = replacements[i];

                //
                // Copy text before this match.
                //
                int copyLength = match - sourceIndex;

                if (copyLength > 0)
                {
                    source.Slice(sourceIndex, copyLength)
                          .CopyTo(destination.Slice(destinationIndex));

                    sourceIndex += copyLength;
                    destinationIndex += copyLength;
                }

                //
                // Write replacement.
                //
                newValue.CopyTo(destination.Slice(destinationIndex));
                destinationIndex += newValue.Length;

                //
                // Skip matched text.
                //
                sourceIndex += oldValueLength;
            }

            //
            // Copy the remaining text in the replacement range.
            //
            int rangeEnd = startIndex + count;

            if (sourceIndex < rangeEnd)
            {
                int remaining = rangeEnd - sourceIndex;

                source.Slice(sourceIndex, remaining)
                      .CopyTo(destination.Slice(destinationIndex));

                destinationIndex += remaining;
            }

            //
            // Copy suffix.
            //
            if (rangeEnd < originalLength)
            {
                source.Slice(rangeEnd, originalLength - rangeEnd)
                      .CopyTo(destination.Slice(destinationIndex));
            }
        }

        private static void ReplaceMatchesRightToLeft(scoped ReadOnlySpan<char> source, scoped Span<char> destination,
            scoped ref ValueListBuilder<int> replacements, int oldValueLength, scoped ReadOnlySpan<char> newValue,
            int originalLength, int finalLength, int startIndex, int count, int delta)
        {
            Debug.Assert(startIndex >= 0);
            Debug.Assert(count >= 0);
            Debug.Assert((uint)startIndex + (uint)count <= (uint)originalLength);

            // Safe: validated by argument checking.
            int rangeEnd = startIndex + count;

            int sourceEnd = originalLength;
            int destinationEnd = finalLength;

            //
            // Copy suffix.
            //
            int suffixLength = originalLength - rangeEnd;

            if (suffixLength > 0 && delta != 0)
            {
                sourceEnd -= suffixLength;
                destinationEnd -= suffixLength;

                if (sourceEnd != destinationEnd)
                {
                    source.Slice(sourceEnd, suffixLength)
                          .CopyTo(destination.Slice(destinationEnd));
                }
            }

            //
            // Replay replacements from right to left.
            //
            for (int i = replacements.Length - 1; i >= 0; i--)
            {
                int match = replacements[i];
                // Safe: every match satisfies
                // match + oldValue.Length <= rangeEnd.
                int sourceAfterMatch = match + oldValueLength;

                //
                // Copy text between this match and the next one (or the suffix).
                //
                int betweenLength = sourceEnd - sourceAfterMatch;

                if (betweenLength > 0)
                {
                    int destinationAfterCopy = destinationEnd - betweenLength;

                    if (delta != 0)
                    {
                        source.Slice(sourceAfterMatch, betweenLength)
                              .CopyTo(destination.Slice(destinationAfterCopy));
                    }

                    destinationEnd = destinationAfterCopy;
                }

                //
                // Write replacement.
                //
                destinationEnd -= newValue.Length;

                newValue.CopyTo(destination.Slice(destinationEnd));

                //
                // Continue processing the text preceding this match.
                //
                sourceEnd = match;
            }

            //
            // Copy prefix.
            //
            int prefixLength = sourceEnd - startIndex;

            if (prefixLength > 0)
            {
                int destinationPrefix = destinationEnd - prefixLength;

                if (delta != 0)
                {
                    source.Slice(startIndex, prefixLength)
                          .CopyTo(destination.Slice(destinationPrefix));
                }

                destinationEnd = destinationPrefix;
            }

            Debug.Assert(destinationEnd == startIndex);
        }

        /// <summary>
        /// Replaces all occurrences of a specified char in this instance with a specified char.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, char, char)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(char oldChar, char newChar)
        {
            ReplaceInternal(oldChar, newChar, 0, Length);
        }

        /// <summary>
        /// Replaces, within a substring of this instance, all occurrences of a specified character with another specified character.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, char, char, int, int)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(char oldChar, char newChar, int startIndex, int count)
        {
            int currentLength = Length;
            if ((uint)startIndex > (uint)currentLength)
            {
                ThrowHelper.ThrowStartIndexArgumentOutOfRange_ArgumentOutOfRange_IndexMustBeLessOrEqual(startIndex);
            }

            if (count < 0 || startIndex > currentLength - count)
            {
                ThrowHelper.ThrowArgumentOutOfRange_IndexMustBeLessOrEqualException(count, ExceptionArgument.count);
            }

            Span<char> span = m_Chars.AsSpan(startIndex, count);
            span.Replace(oldChar, newChar);

            //AssertInvariants();
        }

        #endregion Replace (BCL overloads)

        #region Replace (JDK overloads)

        /// <summary>
        /// Replaces the specified substring in this builder with the specified string.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, int, int, string)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(int startIndex, int count, string newValue)
        {
            if (newValue is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.newValue);
            if ((uint)startIndex > (uint)m_Position)
                ThrowHelper.ThrowStartIndexArgumentOutOfRange_ArgumentOutOfRange_IndexMustBeLessOrEqual(startIndex);
            if (count < 0)
                ThrowHelper.ThrowArgumentOutOfRange_MustBeNonNegative(count, ExceptionArgument.count);

            ReplaceCore(startIndex, count, newValue);
        }

        /// <summary>
        /// Replaces the specified substring in this builder with the specified span.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, int, int, ReadOnlySpan{char})"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(int startIndex, int count, ReadOnlySpan<char> newValue)
        {
            if ((uint)startIndex > (uint)m_Position)
                ThrowHelper.ThrowStartIndexArgumentOutOfRange_ArgumentOutOfRange_IndexMustBeLessOrEqual(startIndex);
            if (count < 0)
                ThrowHelper.ThrowArgumentOutOfRange_MustBeNonNegative(count, ExceptionArgument.count);

            ReplaceCore(startIndex, count, newValue);
        }

        internal void ReplaceCore(int startIndex, int count, ReadOnlySpan<char> newValue)
        {
            Debug.Assert(startIndex >= 0 && startIndex <= m_Position);
            Debug.Assert(count >= 0);

            // Clamp to end of buffer (Harmony/JDK behavior)
            int end = count > m_Position - startIndex
                ? m_Position
                : startIndex + count; // Overflow not possible here

            int replacedLength = end - startIndex;

            // NOTE: If newValue is Empty, the Overlaps() check always fails.
            if (m_Chars.AsSpan().Overlaps(newValue, out int sourceOffset))
            {
                ReplaceCoreOverlapping(startIndex, count, sourceOffset, newValue.Length, replacedLength, end);
                return;
            }

            int delta = newValue.Length - replacedLength;
            if (delta > 0)
            {
                // Need more space.
                //
                // Insert the additional space immediately after the replaced region.
                // This preserves the replacement area while shifting only the tail.
                MakeRoom(end, delta);
            }
            else if (delta < 0)
            {
                // Need less space.
                //
                // Remove only the excess characters after the replacement area.
                RemoveCore(startIndex + newValue.Length, -delta);
            }

            // Overwrite the replacement area.
            if (!newValue.IsEmpty)
            {
                newValue.CopyTo(m_Chars.AsSpan(startIndex));
            }
        }

        private void ReplaceCoreOverlapping(int startIndex, int count, int sourceOffset, int sourceLength, int replacedLength, int end)
        {
            Debug.Assert(sourceLength > 0);
            Debug.Assert(startIndex <= int.MaxValue - sourceLength);

            // Fast path: Exact self-replacement (no-op)
            if (sourceOffset == startIndex && sourceLength == replacedLength)
            {
                return;
            }

            int delta = sourceLength - replacedLength;

            // Common case: Source entirely before the replacement region
            if ((uint)sourceOffset + (uint)sourceLength <= startIndex)
            {
                if (delta > 0)
                {
                    MakeRoom(end, delta);
                }
                else if (delta < 0)
                {
                    RemoveCore(startIndex + sourceLength, -delta);
                }

                // NOTE: We derive a new span here because MakeRoom() could replace our backing buffer.
                // We rely on the fact that MakeRoom() will copy the head chars to the same location as the
                // original buffer.
                m_Chars.AsSpan(sourceOffset, sourceLength).CopyTo(m_Chars.AsSpan(startIndex));
                return;
            }

            char[]? arrayToReturn = null;
            try
            {
                Span<char> temp = sourceLength <= CharStackBufferSize
                    ? stackalloc char[sourceLength]
                    : (arrayToReturn = LocalArrayPool.Instance.Rent(sourceLength)).AsSpan(0, sourceLength);

                m_Chars.AsSpan(sourceOffset, sourceLength)
                    .CopyTo(temp);

                if (delta > 0)
                {
                    MakeRoom(end, delta);
                }
                else if (delta < 0)
                {
                    RemoveCore(startIndex + sourceLength, -delta);
                }

                temp.CopyTo(m_Chars.AsSpan(startIndex));
            }
            finally
            {
                if (arrayToReturn is not null)
                    LocalArrayPool.Instance.Return(arrayToReturn);
            }
        }

        /// <summary>
        /// Replaces the specified substring in this builder with the specified span.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, int, int, StringBuilder)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(int startIndex, int count, StringBuilder newValue)
        {
            if (newValue is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.newValue);
            if ((uint)startIndex > (uint)m_Position)
                ThrowHelper.ThrowStartIndexArgumentOutOfRange_ArgumentOutOfRange_IndexMustBeLessOrEqual(startIndex);
            if (count < 0)
                ThrowHelper.ThrowArgumentOutOfRange_MustBeNonNegative(count, ExceptionArgument.count);


            // Clamp to end of buffer (Harmony/JDK behavior)
            int end = count > m_Position - startIndex
                ? m_Position
                : startIndex + count; // Overflow not possible here

            int replacedLength = end - startIndex;
            int delta = newValue.Length - replacedLength;
            if (delta > 0)
            {
                // Need more space.
                //
                // Insert the additional space immediately after the replaced region.
                // This preserves the replacement area while shifting only the tail.
                MakeRoom(end, delta);
            }
            else if (delta < 0)
            {
                // Need less space.
                //
                // Remove only the excess characters after the replacement area.
                RemoveCore(startIndex + newValue.Length, -delta);
            }

            // Overwrite the replacement area.
            if (newValue.Length > 0)
            {
                newValue.CopyTo(0, m_Chars, startIndex, newValue.Length);
            }
        }

        /// <summary>
        /// Replaces the specified substring in this builder with the specified span.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="J2N.MutableTextBufferExtensions.Replace{TBuilder}(TBuilder, int, int, ICharSequence)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceInternal(int startIndex, int count, ICharSequence newValue)
        {
            if (newValue is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.newValue);
            if ((uint)startIndex > (uint)m_Position)
                ThrowHelper.ThrowStartIndexArgumentOutOfRange_ArgumentOutOfRange_IndexMustBeLessOrEqual(startIndex);
            if (count < 0)
                ThrowHelper.ThrowArgumentOutOfRange_MustBeNonNegative(count, ExceptionArgument.count);

            if (newValue is ISpannable<char> spannable)
            {
                ReplaceCore(startIndex, count, spannable.AsSpan());
                return;
            }

            // Clamp to end of buffer (Harmony/JDK behavior)
            int end = count > m_Position - startIndex
                ? m_Position
                : startIndex + count; // Overflow not possible here

            int replacedLength = end - startIndex;
            int newValueLength = newValue.Length;

            char[]? arrayToReturn = null;
            try
            {
                // If the source doesn't implement ISpannable<char>, we have no way to test
                // whether the implmentation overlaps our memory. So, the only safe approach
                // is to always take a snapshot prior to moving any memory.

                Span<char> temp = newValueLength <= CharStackBufferSize
                    ? stackalloc char[newValueLength]
                    : (arrayToReturn = LocalArrayPool.Instance.Rent(newValueLength)).AsSpan(0, newValueLength);

                if (newValue is ISpanCopyable<char> spanCopyable)
                {
                    spanCopyable.CopyTo(0, temp, newValueLength);
                }
                else if (arrayToReturn is not null && newValue is ICopyable<char> copyable)
                {
                    copyable.CopyTo(0, arrayToReturn, 0, newValueLength);
                }
                else
                {
                    for (int i = 0; i < newValueLength; i++)
                    {
                        temp[i] = newValue[i];
                    }
                }

                int delta = newValueLength - replacedLength;

                if (delta > 0)
                {
                    MakeRoom(end, delta);
                }
                else if (delta < 0)
                {
                    RemoveCore(startIndex + newValueLength, -delta);
                }

                if (newValueLength > 0)
                {
                    temp.CopyTo(m_Chars.AsSpan(startIndex));
                }
            }
            finally
            {
                if (arrayToReturn is not null)
                    LocalArrayPool.Instance.Return(arrayToReturn);
            }
        }

        #endregion Replace (JDK overloads)

        #region ReplaceAll (from JDK String)

        /// <summary>
        /// Replaces all occurrences that match the specified regular expression with the specified replacement string.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.ReplaceAll{TBuilder}(TBuilder, Regex, ReadOnlySpan{char}, int)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceAllInternal(Regex pattern, ReadOnlySpan<char> replacement, int replaceCount = 0)
        {
            if (pattern is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.pattern);
            if (replaceCount < 0)
                ThrowHelper.ThrowArgumentOutOfRangeException_NeedNonNegNum(replaceCount, ExceptionArgument.replaceCount);

            ReplaceAllCore(pattern, replacement, 0, Length, replaceCount);
        }

        /// <summary>
        /// Replaces all occurrences that match the specified regular expression with the specified replacement string.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.ReplaceAll{TBuilder}(TBuilder, string, ReadOnlySpan{char}, int)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceAllInternal(string pattern, ReadOnlySpan<char> replacement, int replaceCount = 0)
        {
            if (pattern is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.pattern);
            if (replaceCount < 0)
                ThrowHelper.ThrowArgumentOutOfRangeException_NeedNonNegNum(replaceCount, ExceptionArgument.replaceCount);

            ReplaceAllCore(pattern, replacement, 0, Length, replaceCount);
        }

        /// <summary>
        /// Replaces all occurrences within the specified substring that match the specified regular expression
        /// with the specified replacement string.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.ReplaceAll{TBuilder}(TBuilder, Regex, ReadOnlySpan{char}, int, int, int)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceAllInternal(Regex pattern, ReadOnlySpan<char> replacement, int startIndex, int count, int replaceCount = 0)
        {
            if (pattern is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.pattern);

            int currentLength = Length;
            if ((uint)startIndex > (uint)currentLength)
                ThrowHelper.ThrowStartIndexArgumentOutOfRange_ArgumentOutOfRange_IndexMustBeLessOrEqual(startIndex);
            if (count < 0 || startIndex > currentLength - count)
                ThrowHelper.ThrowArgumentOutOfRangeException(count, ExceptionArgument.count, ExceptionResource.ArgumentOutOfRange_IndexMustBeLessOrEqual);
            if (replaceCount < 0)
                ThrowHelper.ThrowArgumentOutOfRangeException_NeedNonNegNum(replaceCount, ExceptionArgument.replaceCount);

            ReplaceAllCore(pattern, replacement, startIndex, count, replaceCount);
        }

        /// <summary>
        /// Replaces all occurrences within the specified substring that match the specified regular expression
        /// with the specified replacement string.
        /// </summary>
        /// <remarks>
        /// The public API and full documentation live in
        /// <see cref="MutableTextBufferExtensions.ReplaceAll{TBuilder}(TBuilder, string, ReadOnlySpan{char}, int, int, int)"/>.
        /// Update that documentation if the behavior changes.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        [CodeGenerationExtensionImplementation]
        internal void ReplaceAllInternal(string pattern, ReadOnlySpan<char> replacement, int startIndex, int count, int replaceCount = 0)
        {
            if (pattern is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.pattern);

            int currentLength = Length;
            if ((uint)startIndex > (uint)currentLength)
                ThrowHelper.ThrowStartIndexArgumentOutOfRange_ArgumentOutOfRange_IndexMustBeLessOrEqual(startIndex);
            if (count < 0 || startIndex > currentLength - count)
                ThrowHelper.ThrowArgumentOutOfRangeException(count, ExceptionArgument.count, ExceptionResource.ArgumentOutOfRange_IndexMustBeLessOrEqual);
            if (replaceCount < 0)
                ThrowHelper.ThrowArgumentOutOfRangeException_NeedNonNegNum(replaceCount, ExceptionArgument.replaceCount);

            ReplaceAllCore(pattern, replacement, startIndex, count, replaceCount);
        }

        private void ReplaceAllCore(Regex pattern, ReadOnlySpan<char> replacement, int startIndex, int count, int replaceCount)
        {
            if (RequiresReplacementParsing(replacement))
            {
                ReplaceAllWithSubstitutions(pattern, replacement, startIndex, count, replaceCount);
                return;
            }

            var replacements = new ValueListBuilder<TextMatch>(stackalloc TextMatch[64]);

            try
            {
                FindMatches(ref replacements, pattern, m_Chars.AsSpan(0, m_Position), startIndex, count, replaceCount);

                if (replacements.Length == 0)
                    return;

                ReplaceMatches(ref replacements, replacement, startIndex, count);
            }
            finally
            {
                replacements.Dispose();
            }
        }

        private void ReplaceAllCore(string pattern, ReadOnlySpan<char> replacement, int startIndex, int count, int replaceCount)
        {
            if (RequiresReplacementParsing(replacement))
            {
                ReplaceAllWithSubstitutions(pattern, replacement, startIndex, count, replaceCount);
                return;
            }

            var replacements = new ValueListBuilder<TextMatch>(stackalloc TextMatch[32]);

            try
            {
                FindMatches(ref replacements, m_Chars.AsSpan(0, m_Position), pattern, startIndex, count, replaceCount);

                if (replacements.Length == 0)
                    return;

                ReplaceMatches(ref replacements, replacement, startIndex, count);
            }
            finally
            {
                replacements.Dispose();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool RequiresReplacementParsing(ReadOnlySpan<char> replacement)
        {
            // If the regex contains a dollar sign, we need to parse the replacement string
            // to handle backreferences.
            return replacement.IndexOf('$') >= 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool AppendMatch(ref ValueListBuilder<TextMatch> replacements, int matchIndex, int matchLength, int startIndex, int rangeEnd, int replaceCount)
        {
            if (matchIndex < startIndex || (uint)matchIndex + (uint)matchLength > (uint)rangeEnd)
                return true;

            replacements.Append(new TextMatch(matchIndex, matchLength));

            return replaceCount == 0 || replacements.Length < replaceCount;
        }

        private static void FindMatches(ref ValueListBuilder<TextMatch> replacements, Regex pattern, scoped ReadOnlySpan<char> source, int startIndex, int count, int replaceCount)
        {
            int rangeEnd = startIndex + count;

#if FEATURE_REGEX_ENUMERATEMATCHES
            if (!pattern.RightToLeft)
            {
                Regex.ValueMatchEnumerator matches = pattern.EnumerateMatches(source);

                while (matches.MoveNext())
                {
                    ValueMatch match = matches.Current;

                    if (!AppendMatch(
                        ref replacements,
                        match.Index,
                        match.Length,
                        startIndex,
                        rangeEnd,
                        replaceCount))
                    {
                        break;
                    }
                }

                return;
            }
#endif

            // The legacy API requires a string. This is also used for RightToLeft
            // matching so that the results can be recorded in ascending index order.
            string input = source.ToString();
            MatchCollection stringMatches = pattern.Matches(input);

            if (pattern.RightToLeft)
            {
                // Select matches in the order they were discovered (right to left).
                foreach (Match match in stringMatches)
                {
                    if (!AppendMatch(
                        ref replacements,
                        match.Index,
                        match.Length,
                        startIndex,
                        rangeEnd,
                        replaceCount))
                    {
                        break;
                    }
                }

                // The matches were recorded in reverse order, so we need to reverse them back to ascending index order.
                replacements.Reverse();
            }
            else
            {
                foreach (Match match in stringMatches)
                {
                    if (!AppendMatch(
                        ref replacements,
                        match.Index,
                        match.Length,
                        startIndex,
                        rangeEnd,
                        replaceCount))
                    {
                        break;
                    }
                }
            }
        }

        private static void FindMatches(ref ValueListBuilder<TextMatch> replacements, scoped ReadOnlySpan<char> source, string pattern, int startIndex, int count, int replaceCount)
        {
            int rangeEnd = startIndex + count;

#if FEATURE_REGEX_ENUMERATEMATCHES
            Regex.ValueMatchEnumerator matches = Regex.EnumerateMatches(source, pattern);

            while (matches.MoveNext())
            {
                ValueMatch match = matches.Current;

                if (!AppendMatch(
                    ref replacements,
                    match.Index,
                    match.Length,
                    startIndex,
                    rangeEnd,
                    replaceCount))
                {
                    break;
                }
            }
#else
            // The legacy API requires a string.
            string input = source.ToString();
            MatchCollection stringMatches = Regex.Matches(input, pattern);

            foreach (Match match in stringMatches)
            {
                if (!AppendMatch(
                    ref replacements,
                    match.Index,
                    match.Length,
                    startIndex,
                    rangeEnd,
                    replaceCount))
                {
                    break;
                }
            }
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ReplaceMatches(ref ValueListBuilder<TextMatch> replacements, ReadOnlySpan<char> replacement, int startIndex, int count)
        {
            long prefixDelta = 0;
            bool canReplaceLeftToRight = true;
            bool canReplaceRightToLeft = true;

            for (int i = 0; i < replacements.Length; i++)
            {
                TextMatch match = replacements[i];

                // Right-to-left replacement requires the cumulative delta
                // preceding each match to be nonnegative.
                if (prefixDelta < 0)
                    canReplaceRightToLeft = false;

                prefixDelta += (long)replacement.Length - match.Length;

                // Left-to-right replacement requires the cumulative delta
                // through each match to be nonpositive.
                if (prefixDelta > 0)
                    canReplaceLeftToRight = false;
            }

            // Also check the final cumulative delta for right-to-left safety.
            if (prefixDelta < 0)
                canReplaceRightToLeft = false;

            int delta = (int)prefixDelta;

            if (delta != prefixDelta)
                throw new OutOfMemoryException();

            if ((uint)delta + (uint)m_Position > (uint)m_Chars.Length)
            {
                // Expansion writes into a different array, so newValue can
                // continue to refer to the existing buffer safely.
                ReplaceMatchesWithExpansion(ref replacements, delta, replacement, startIndex, count);
                return;
            }

            if (!canReplaceLeftToRight && !canReplaceRightToLeft)
            {
                // Neither in-place direction is safe. Write the result into
                // temporary storage, then copy it back to the existing buffer.
                ReplaceMatchesWithSnapshot(ref replacements, delta, replacement, startIndex, count);
                return;
            }

            // If both directions are safe, prefer right-to-left. This preserves
            // the existing behavior for the zero-delta case.
            bool replaceLeftToRight = canReplaceLeftToRight && !canReplaceRightToLeft;

            if (replacement.Overlaps(m_Chars))
            {
                ReplaceMatchesOverlapping(ref replacements, delta, replacement, startIndex, count, replaceLeftToRight);
                return;
            }

            ReplaceMatchesCore(ref replacements, delta, replacement, startIndex, count, replaceLeftToRight);
        }

        private void ReplaceMatchesWithSnapshot(ref ValueListBuilder<TextMatch> replacements, int delta, ReadOnlySpan<char> replacement, int startIndex, int count)
        {
            int originalLength = m_Position;
            int finalLength = originalLength + delta;

            char[]? buffer = null;

            try
            {
                Span<char> temp = finalLength <= CharStackBufferSize
                    ? stackalloc char[finalLength]
                    : (buffer = LocalArrayPool.Instance.Rent(finalLength)).AsSpan(0, finalLength);

                // The left-to-right helper starts at startIndex, so preserve
                // the prefix separately. The helper will write everything after it.
                if (startIndex > 0)
                    m_Chars.AsSpan(0, startIndex).CopyTo(temp);

                ReplaceMatchesLeftToRight(
                    m_Chars,
                    temp,
                    ref replacements,
                    replacement,
                    originalLength,
                    startIndex,
                    count);

                // All reads from m_Chars and newValue have now completed.
                // This is safe even when newValue aliases any part of m_Chars.
                temp.CopyTo(m_Chars);

                m_Position = finalLength;
            }
            finally
            {
                if (buffer is not null)
                    LocalArrayPool.Instance.Return(buffer);
            }
        }

        private void ReplaceMatchesCore(scoped ref ValueListBuilder<TextMatch> replacements, int delta, scoped ReadOnlySpan<char> replacement, int startIndex, int count, bool replaceLeftToRight)
        {
            Debug.Assert((uint)(m_Position + delta) <= (uint)m_Chars.Length);

            int originalLength = m_Position;
            int finalLength = originalLength + delta;

            if (replaceLeftToRight)
            {
                ReplaceMatchesLeftToRight(m_Chars, m_Chars, ref replacements, replacement, originalLength, startIndex, count);
            }
            else
            {
                ReplaceMatchesRightToLeft(m_Chars, m_Chars, ref replacements, replacement, originalLength, finalLength, startIndex, count);
            }

            m_Position = finalLength;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ReplaceMatchesOverlapping(ref ValueListBuilder<TextMatch> replacements, int delta, ReadOnlySpan<char> newValue, int startIndex, int count, bool replaceLeftToRight)
        {
            char[]? buffer = null;

            try
            {
                Span<char> temp = newValue.Length <= CharStackBufferSize
                    ? stackalloc char[newValue.Length]
                    : (buffer = LocalArrayPool.Instance.Rent(newValue.Length)).AsSpan(0, newValue.Length);

                newValue.CopyTo(temp);

                ReplaceMatchesCore(ref replacements, delta, temp, startIndex, count, replaceLeftToRight);
            }
            finally
            {
                if (buffer is not null)
                    LocalArrayPool.Instance.Return(buffer);
            }
        }

        private void ReplaceMatchesWithExpansion(ref ValueListBuilder<TextMatch> replacements, int delta, ReadOnlySpan<char> replacement, int startIndex, int count)
        {
            Debug.Assert((uint)delta + (uint)m_Position > (uint)m_Chars.Length);

            int originalLength = m_Position;
            int finalLength = originalLength + delta;

            if ((uint)finalLength > (uint)m_MaxCapacity)
            {
                ThrowHelper.ThrowArgumentOutOfRangeException(ExceptionArgument.requiredLength, ExceptionResource.ArgumentOutOfRange_SmallCapacity);
            }

            char[] oldArray = m_Chars;
            char[] newArray = allocator.Allocate(CalculateNewArrayLength(delta));

            ReadOnlySpan<char> source = oldArray;
            Span<char> destination = newArray;

            //
            // Copy prefix before replacement range.
            //
            if (startIndex > 0)
            {
                source.Slice(0, startIndex)
                    .CopyTo(destination);
            }

            ReplaceMatchesLeftToRight(source, destination, ref replacements, replacement, originalLength, startIndex, count);

            m_Chars = newArray;
            m_Position = finalLength;
            allocator.Return(oldArray);
        }

        private static void ReplaceMatchesLeftToRight(scoped ReadOnlySpan<char> source, scoped Span<char> destination,
            scoped ref ValueListBuilder<TextMatch> replacements, scoped ReadOnlySpan<char> replacement,
            int originalLength, int startIndex, int count)
        {
            Debug.Assert(startIndex >= 0);
            Debug.Assert(count >= 0);
            Debug.Assert((uint)startIndex + (uint)count <= (uint)originalLength);

            int sourceIndex = startIndex;
            int destinationIndex = startIndex;

            //
            // Replay replacements from left to right.
            //
            for (int i = 0; i < replacements.Length; i++)
            {
                TextMatch match = replacements[i];

                //
                // Copy text before this match.
                //
                int copyLength = match.Index - sourceIndex;

                if (copyLength > 0)
                {
                    source.Slice(sourceIndex, copyLength)
                          .CopyTo(destination.Slice(destinationIndex));

                    sourceIndex += copyLength;
                    destinationIndex += copyLength;
                }

                //
                // Write replacement.
                //
                replacement.CopyTo(destination.Slice(destinationIndex));
                destinationIndex += replacement.Length;

                //
                // Skip matched text.
                //
                sourceIndex += match.Length;
            }

            //
            // Copy the remaining text in the replacement range.
            //
            int rangeEnd = startIndex + count;

            if (sourceIndex < rangeEnd)
            {
                int remaining = rangeEnd - sourceIndex;

                source.Slice(sourceIndex, remaining)
                      .CopyTo(destination.Slice(destinationIndex));

                destinationIndex += remaining;
            }

            //
            // Copy suffix.
            //
            if (rangeEnd < originalLength)
            {
                source.Slice(rangeEnd, originalLength - rangeEnd)
                      .CopyTo(destination.Slice(destinationIndex));
            }
        }

        private static void ReplaceMatchesRightToLeft(scoped ReadOnlySpan<char> source, scoped Span<char> destination,
            scoped ref ValueListBuilder<TextMatch> replacements, scoped ReadOnlySpan<char> replacement,
            int originalLength, int finalLength, int startIndex, int count)
        {
            Debug.Assert(startIndex >= 0);
            Debug.Assert(count >= 0);
            Debug.Assert((uint)startIndex + (uint)count <= (uint)originalLength);

            int rangeEnd = startIndex + count;

            int sourceEnd = originalLength;
            int destinationEnd = finalLength;

            // Copy suffix.
            int suffixLength = originalLength - rangeEnd;

            if (suffixLength > 0)
            {
                sourceEnd -= suffixLength;
                destinationEnd -= suffixLength;

                if (sourceEnd != destinationEnd)
                {
                    source.Slice(sourceEnd, suffixLength)
                          .CopyTo(destination.Slice(destinationEnd));
                }
            }

            // Replay replacements from right to left.
            for (int i = replacements.Length - 1; i >= 0; i--)
            {
                TextMatch match = replacements[i];

                int sourceAfterMatch = match.Index + match.Length;

                // Copy text between this match and the next one (or the suffix).
                int betweenLength = sourceEnd - sourceAfterMatch;

                if (betweenLength > 0)
                {
                    int destinationAfterCopy = destinationEnd - betweenLength;

                    if (sourceAfterMatch != destinationAfterCopy)
                    {
                        source.Slice(sourceAfterMatch, betweenLength)
                              .CopyTo(destination.Slice(destinationAfterCopy));
                    }

                    destinationEnd = destinationAfterCopy;
                }

                // Write replacement.
                destinationEnd -= replacement.Length;

                replacement.CopyTo(destination.Slice(destinationEnd));

                sourceEnd = match.Index;
            }

            // Copy prefix.
            int prefixLength = sourceEnd - startIndex;

            if (prefixLength > 0)
            {
                int destinationPrefix = destinationEnd - prefixLength;

                if (destinationPrefix != startIndex)
                {
                    source.Slice(startIndex, prefixLength)
                          .CopyTo(destination.Slice(destinationPrefix));
                }

                destinationEnd = destinationPrefix;
            }

            Debug.Assert(destinationEnd == startIndex);
        }

        private void ReplaceAllWithSubstitutions(Regex pattern, ReadOnlySpan<char> replacement, int startIndex, int count, int replaceCount)
        {
            string input = m_Chars.AsSpan(0, m_Position).ToString();
            ReadOnlySpan<char> source = input.AsSpan();

            RegexGroupMetadata groupMetadata = RegexGroupMetadata.Create(pattern);
            MatchCollection matches = pattern.Matches(input);

            var replacements = new ValueListBuilder<TextMatchWithSubstitution>(stackalloc TextMatchWithSubstitution[32]);
            var replacementBuilder = new ValueStringBuilder(stackalloc char[256]);

            try
            {
                int rangeEnd = startIndex + count;

                foreach (Match match in matches)
                {
                    if (!AppendMatchWithSubstitution(
                        ref replacements,
                        ref replacementBuilder,
                        replacement,
                        source,
                        pattern.Options,
                        match,
                        groupMetadata,
                        startIndex,
                        rangeEnd,
                        replaceCount))
                    {
                        break;
                    }
                }

                if (replacements.Length == 0)
                {
                    if (ContainsOverflowingGroupNumber(replacement))
                        ThrowInvalidGroupNumber(replacement, pattern.Options);

                    return;
                }

                // MatchCollection enumerates right-to-left for a RightToLeft regex.
                // Restore ascending source-index order without moving replacement text.
                if (pattern.RightToLeft)
                    replacements.Reverse();

                ReplaceMatchesWithSubstitutions(
                    ref replacements,
                    replacementBuilder.AsSpan(),
                    startIndex,
                    count);
            }
            finally
            {
                replacementBuilder.Dispose();
                replacements.Dispose();
            }
        }

        private void ReplaceAllWithSubstitutions(string pattern, ReadOnlySpan<char> replacement, int startIndex, int count, int replaceCount)
        {
            // For now, we just cascade this. Maybe someday we can implement a more efficient path that doesn't require compiling the regex.
            ReplaceAllWithSubstitutions(new Regex(pattern), replacement, startIndex, count, replaceCount);
        }

        private void ReplaceMatchesWithSubstitutions(
            ref ValueListBuilder<TextMatchWithSubstitution> replacements,
            ReadOnlySpan<char> replacementBuffer,
            int startIndex,
            int count)
        {
            long totalDelta = 0;
            long prefixDelta = 0;
            bool canReplaceLeftToRight = true;
            bool canReplaceRightToLeft = true;

            for (int i = 0; i < replacements.Length; i++)
            {
                TextMatchWithSubstitution match = replacements[i];
                long matchDelta = (long)match.ReplacementLength - match.Length;

                // Right-to-left replacement is safe only if the preceding
                // matches have not shifted this match to the left.
                if (prefixDelta < 0)
                    canReplaceRightToLeft = false;

                totalDelta += matchDelta;
                prefixDelta += matchDelta;

                // Left-to-right replacement is safe only if the preceding
                // matches, including this one, have not shifted the output
                // position to the right of the source position.
                if (prefixDelta > 0)
                    canReplaceLeftToRight = false;
            }

            int delta = (int)totalDelta;

            if (delta != totalDelta)
                throw new OutOfMemoryException();

            long finalLengthLong = (long)m_Position + delta;
            int finalLength = (int)finalLengthLong;

            if (finalLength != finalLengthLong)
                throw new OutOfMemoryException();

            if (finalLength <= m_Chars.Length)
            {
                if (canReplaceLeftToRight)
                {
                    ReplaceMatchesWithSubstitutionsLeftToRight(
                        m_Chars,
                        m_Chars,
                        m_Position,
                        ref replacements,
                        replacementBuffer);
                }
                else if (canReplaceRightToLeft)
                {
                    ReplaceMatchesWithSubstitutionsRightToLeft(
                        m_Chars,
                        m_Chars,
                        m_Position,
                        finalLength,
                        ref replacements,
                        replacementBuffer);
                }
                else
                {
                    // Neither direction is safe for in-place mutation.
                    // Write into temporary storage, then copy the result back.
                    char[]? buffer = null;
                    Span<char> temp = finalLength <= CharStackBufferSize
                        ? stackalloc char[finalLength]
                        : (buffer = LocalArrayPool.Instance.Rent(finalLength)).AsSpan(0, finalLength);
                    try
                    {
                        ReplaceMatchesWithSubstitutionsLeftToRight(
                            m_Chars.AsSpan(0, m_Position),
                            temp,
                            m_Position,
                            ref replacements,
                            replacementBuffer);

                        temp.CopyTo(m_Chars);
                    }
                    finally
                    {
                        if (buffer is not null)
                            LocalArrayPool.Instance.Return(buffer);
                    }
                }
            }
            else
            {
                ReplaceMatchesWithSubstitutionsWithExpansion(
                    ref replacements,
                    delta,
                    m_Position,
                    finalLength,
                    replacementBuffer);
            }

            m_Position = finalLength;

            Debug.Assert(startIndex >= 0);
            Debug.Assert(count >= 0);
        }

        private void ReplaceMatchesWithSubstitutionsWithExpansion(
            ref ValueListBuilder<TextMatchWithSubstitution> replacements,
            int delta,
            int sourceLength,
            int finalLength,
            scoped ReadOnlySpan<char> replacementBuffer)
        {
            if ((uint)finalLength > (uint)m_MaxCapacity)
            {
                ThrowHelper.ThrowArgumentOutOfRangeException(ExceptionArgument.requiredLength, ExceptionResource.ArgumentOutOfRange_SmallCapacity);
            }

            char[] oldArray = m_Chars;
            char[] newArray = allocator.Allocate(CalculateNewArrayLength(delta));

            ReadOnlySpan<char> source = oldArray;
            Span<char> destination = newArray;

            // Copy prefix before replacement range + replacements
            ReplaceMatchesWithSubstitutionsLeftToRight(source, destination, sourceLength, ref replacements, replacementBuffer);

            m_Chars = newArray;
            m_Position = finalLength;
            allocator.Return(oldArray);
        }

        private static void ReplaceMatchesWithSubstitutionsLeftToRight(
            scoped ReadOnlySpan<char> source,
            scoped Span<char> destination,
            int sourceLength,
            ref ValueListBuilder<TextMatchWithSubstitution> replacements,
            scoped ReadOnlySpan<char> replacementBuffer)
        {
            int sourceIndex = 0;
            int destinationIndex = 0;

            for (int i = 0; i < replacements.Length; i++)
            {
                TextMatchWithSubstitution match = replacements[i];

                // Copy the unchanged text preceding this match.
                int unchangedLength = match.Index - sourceIndex;

                source.Slice(sourceIndex, unchangedLength).CopyTo(
                    destination.Slice(destinationIndex, unchangedLength));

                sourceIndex += unchangedLength;
                destinationIndex += unchangedLength;

                // Copy the replacement text.
                ReadOnlySpan<char> replacement = replacementBuffer.Slice(
                    match.ReplacementIndex,
                    match.ReplacementLength);

                replacement.CopyTo(destination.Slice(destinationIndex, replacement.Length));

                sourceIndex += match.Length;
                destinationIndex += replacement.Length;
            }

            // Copy the remaining unchanged text, including the suffix.
            int remainingLength = sourceLength - sourceIndex;

            source.Slice(sourceIndex, remainingLength).CopyTo(
                destination.Slice(destinationIndex, remainingLength));
        }

        private static void ReplaceMatchesWithSubstitutionsRightToLeft(
            scoped ReadOnlySpan<char> source,
            scoped Span<char> destination,
            int sourceLength,
            int finalLength,
            ref ValueListBuilder<TextMatchWithSubstitution> replacements,
            scoped ReadOnlySpan<char> replacementBuffer)
        {
            int sourceIndex = sourceLength;
            int destinationIndex = finalLength;

            for (int i = replacements.Length - 1; i >= 0; i--)
            {
                TextMatchWithSubstitution match = replacements[i];

                int matchEnd = match.Index + match.Length;

                // Copy the unchanged text following this match.
                int unchangedLength = sourceIndex - matchEnd;

                destinationIndex -= unchangedLength;

                source.Slice(matchEnd, unchangedLength).CopyTo(
                    destination.Slice(destinationIndex, unchangedLength));

                sourceIndex = match.Index;

                // Copy the replacement text.
                destinationIndex -= match.ReplacementLength;

                replacementBuffer.Slice(
                    match.ReplacementIndex,
                    match.ReplacementLength).CopyTo(
                        destination.Slice(destinationIndex, match.ReplacementLength));
            }

            // Copy the unchanged prefix preceding the first match.
            source.Slice(0, sourceIndex).CopyTo(
                destination.Slice(0, sourceIndex));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool AppendMatchWithSubstitution(
            ref ValueListBuilder<TextMatchWithSubstitution> replacements,
            ref ValueStringBuilder replacementBuilder,
            ReadOnlySpan<char> replacement,
            ReadOnlySpan<char> source,
            RegexOptions options,
            Match match,
            RegexGroupMetadata groupMetadata,
            int startIndex,
            int rangeEnd,
            int replaceCount)
        {
            if (match.Index < startIndex ||
                (uint)match.Index + (uint)match.Length > (uint)rangeEnd)
            {
                return true;
            }

            int replacementIndex = replacementBuilder.Length;

            AppendSubstitution(
                ref replacementBuilder,
                replacement,
                source,
                options,
                match,
                groupMetadata);

            int replacementLength = replacementBuilder.Length - replacementIndex;

            replacements.Append(new TextMatchWithSubstitution(
                match.Index,
                match.Length,
                replacementIndex,
                replacementLength));

            return replaceCount == 0 || replacements.Length < replaceCount;
        }

        private static void AppendSubstitution(
            ref ValueStringBuilder replacementBuilder,
            ReadOnlySpan<char> replacement,
            ReadOnlySpan<char> source,
            RegexOptions options,
            Match match,
            RegexGroupMetadata groupMetadata)
        {
            bool isECMAScript = (options & RegexOptions.ECMAScript) != 0;
            int position = 0;

            while (position < replacement.Length)
            {
                int specialIndex = replacement.Slice(position).IndexOf('$');

                if (specialIndex < 0)
                {
                    replacementBuilder.Append(replacement.Slice(position));
                    break;
                }

                specialIndex += position;

                // Append ordinary text preceding the substitution.
                if (specialIndex > position)
                {
                    replacementBuilder.Append(
                        replacement.Slice(position, specialIndex - position));
                }

                position = specialIndex + 1;

                // A trailing dollar sign is literal.
                if (position >= replacement.Length)
                {
                    replacementBuilder.Append('$');
                    break;
                }

                char substitution = replacement[position];

                switch (substitution)
                {
                    case '$':
                        // $$ - literal dollar sign.
                        replacementBuilder.Append('$');
                        position++;
                        break;

                    case '&':
                        // $& - entire match.
                        replacementBuilder.Append(source.Slice(match.Index, match.Length));
                        position++;
                        break;

                    case '`':
                        // $` - input preceding the match.
                        replacementBuilder.Append(source.Slice(0, match.Index));
                        position++;
                        break;

                    case '\'':
                        // $' - input following the match.
                        replacementBuilder.Append(source.Slice(match.Index + match.Length));
                        position++;
                        break;

                    case '+':
                        {
                            int groupNumber = groupMetadata.LastGroupNumber;

                            if (groupNumber >= 0)
                            {
                                Group group = match.Groups[groupNumber];

                                if (group.Success)
                                    replacementBuilder.Append(source.Slice(group.Index, group.Length));
                            }

                            position++;
                            break;
                        }

                    case '_':
                        // $_ - entire input.
                        replacementBuilder.Append(source);
                        position++;
                        break;

                    case '{':
                        {
                            // ${name} - named or numbered group.
                            int nameStart = position + 1;
                            int nameEnd = nameStart;

                            // A group name consists of word characters.
                            while (nameEnd < replacement.Length &&
                                IsBoundaryWordChar(replacement[nameEnd]))
                            {
                                nameEnd++;
                            }

                            // A closing brace must immediately follow the group name.
                            if (nameEnd < replacement.Length && replacement[nameEnd] == '}')
                            {
                                ReadOnlySpan<char> groupName = replacement.Slice(nameStart, nameEnd - nameStart);

                                if (TryParseGroupNumber(groupName, out int numericGroupNumber, out bool overflow))
                                {
                                    if (overflow)
                                        ThrowInvalidGroupNumber(replacement, options);

                                    if (groupMetadata.ContainsGroupNumber(numericGroupNumber))
                                    {
                                        Group group = match.Groups[numericGroupNumber];

                                        if (group.Success)
                                            replacementBuilder.Append(source.Slice(group.Index, group.Length));

                                        position = nameEnd + 1;
                                    }
                                    else
                                    {
                                        // An undefined group number is literal.
                                        replacementBuilder.Append('$');
                                    }
                                }
                                else if (groupMetadata.TryGetGroupNumber(groupName, out int groupNumber))
                                {
                                    Group group = match.Groups[groupNumber];

                                    if (group.Success)
                                        replacementBuilder.Append(source.Slice(group.Index, group.Length));

                                    position = nameEnd + 1;
                                }
                                else
                                {
                                    // The substitution is not recognized.
                                    // Leave the opening brace and everything following it
                                    // for the next iteration, so nested substitutions are processed.
                                    replacementBuilder.Append('$');
                                }
                            }
                            else
                            {
                                // No closing brace immediately follows the group name.
                                replacementBuilder.Append('$');
                            }

                            break;
                        }

                    default:
                        {
                            if ((uint)(substitution - '0') <= 9)
                            {
                                if (isECMAScript)
                                {
                                    int digitsStart = position;

                                    ParseGroupNumber(
                                        replacement,
                                        ref position,
                                        groupMetadata,
                                        out bool overflow,
                                        out int lastValidGroupNumber,
                                        out int lastValidPosition);

                                    if (overflow)
                                    {
                                        ThrowInvalidGroupNumber(replacement, options);
                                    }
                                    else if (lastValidGroupNumber >= 0)
                                    {
                                        position = lastValidPosition;

                                        Group group = match.Groups[lastValidGroupNumber];

                                        if (group.Success)
                                            replacementBuilder.Append(source.Slice(group.Index, group.Length));
                                    }
                                    else
                                    {
                                        // No valid group number: preserve the dollar sign literally.
                                        // Leave the digits for the next iteration.
                                        replacementBuilder.Append('$');
                                        position = digitsStart;
                                    }
                                }
                                else
                                {
                                    // Ordinary mode: all consecutive digits form one group number.
                                    int groupNumber = ParseGroupNumber(
                                        replacement,
                                        ref position,
                                        null,
                                        out bool overflow,
                                        out _,
                                        out _);

                                    if (overflow)
                                    {
                                        ThrowInvalidGroupNumber(replacement, options);
                                    }
                                    else if (groupMetadata.ContainsGroupNumber(groupNumber))
                                    {
                                        Group group = match.Groups[groupNumber];

                                        if (group.Success)
                                            replacementBuilder.Append(source.Slice(group.Index, group.Length));
                                    }
                                    else
                                    {
                                        // An undefined group number is literal.
                                        replacementBuilder.Append(
                                            replacement.Slice(specialIndex, position - specialIndex));
                                    }
                                }
                            }
                            else
                            {
                                // An unrecognized substitution is literal.
                                replacementBuilder.Append('$');
                            }

                            break;
                        }
                }
            }
        }

        private static bool ContainsOverflowingGroupNumber(ReadOnlySpan<char> replacement)
        {
            int position = 0;

            while (position < replacement.Length)
            {
                int dollarIndex = replacement.Slice(position).IndexOf('$');

                if (dollarIndex < 0)
                    return false;

                position += dollarIndex + 1;

                if (position >= replacement.Length)
                    return false;

                char next = replacement[position];

                if (next == '$')
                {
                    position++;
                }
                else if (next == '{')
                {
                    int nameStart = position + 1;
                    int closingBrace = replacement.Slice(nameStart).IndexOf('}');

                    if (closingBrace < 0)
                        return false;

                    ReadOnlySpan<char> groupName = replacement.Slice(nameStart, closingBrace);

                    if (TryParseGroupNumber(groupName, out _, out bool overflow) && overflow)
                        return true;

                    position += closingBrace + 2;
                }
                else if ((uint)(next - '0') <= 9)
                {
                    ParseGroupNumber(
                        replacement,
                        ref position,
                        null,
                        out bool overflow,
                        out _,
                        out _);

                    if (overflow)
                        return true;
                }
                else
                {
                    position++;
                }
            }

            return false;
        }

        private static bool TryParseGroupNumber(ReadOnlySpan<char> value, out int groupNumber, out bool overflow)
        {
            groupNumber = 0;
            overflow = false;

            if (value.IsEmpty)
                return false;

            for (int i = 0; i < value.Length; i++)
            {
                int digit = value[i] - '0';

                if ((uint)digit > 9)
                    return false;

                if (groupNumber > (int.MaxValue - digit) / 10)
                {
                    overflow = true;
                }
                else if (!overflow)
                {
                    groupNumber = groupNumber * 10 + digit;
                }
            }

            return true;
        }

        private static int ParseGroupNumber(
            ReadOnlySpan<char> replacement,
            ref int position,
            RegexGroupMetadata? groupMetadata,
            out bool overflow,
            out int lastValidGroupNumber,
            out int lastValidPosition)
        {
            int groupNumber = 0;
            int digitsStart = position;

            overflow = false;
            lastValidGroupNumber = -1;
            lastValidPosition = digitsStart;

            while (position < replacement.Length)
            {
                char digit = replacement[position];

                if ((uint)(digit - '0') > 9)
                    break;

                int digitValue = digit - '0';

                if (groupNumber > (int.MaxValue - digitValue) / 10)
                {
                    overflow = true;
                }
                else if (!overflow)
                {
                    groupNumber = groupNumber * 10 + digitValue;

                    if (groupMetadata is not null &&
                        groupMetadata.ContainsGroupNumber(groupNumber))
                    {
                        lastValidGroupNumber = groupNumber;
                        lastValidPosition = position + 1;
                    }
                }

                position++;
            }

            return groupNumber;
        }

        [DoesNotReturn]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowInvalidGroupNumber(ReadOnlySpan<char> replacement, RegexOptions options)
        {
            Regex.Replace( string.Empty,string.Empty, replacement.ToString(), options);

            // The framework should always reject the overflowing group number.
            throw new InvalidOperationException("The Regex replacement parser did not reject an overflowing group number.");
        }

        // From RegexCharClass: https://github.com/dotnet/runtime/blob/v11.0.0/src/libraries/System.Text.RegularExpressions/src/System/Text/RegularExpressions/RegexCharClass.cs

        /// <summary>Determines whether a character is considered a word character for the purposes of testing a word character boundary.</summary>
        private static bool IsBoundaryWordChar(char ch)
        {
            // According to UTS#18 Unicode Regular Expressions (http://www.unicode.org/reports/tr18/)
            // RL 1.4 Simple Word Boundaries  The class of <word_character> includes all Alphabetic
            // values from the Unicode character database, from UnicodeData.txt [UData], plus the U+200C
            // ZERO WIDTH NON-JOINER and U+200D ZERO WIDTH JOINER.
            const char ZeroWidthNonJoiner = '\u200C', ZeroWidthJoiner = '\u200D';

            // Bitmap for whether each character 0 through 127 is in [\\w]
            ReadOnlySpan<byte> ascii = WordCharAsciiLookup;

            // If the char is ASCII, look it up in the bitmap. Otherwise, query its Unicode category.
            int chDiv8 = ch >> 3;
            return (uint)chDiv8 < (uint)ascii.Length ?
                (ascii[chDiv8] & (1 << (ch & 0x7))) != 0 :
                (IsWordCategory(CharUnicodeInfo.GetUnicodeCategory(ch)) ||
                (ch == ZeroWidthJoiner | ch == ZeroWidthNonJoiner));
        }

        private static bool IsWordCategory(UnicodeCategory category) =>
            (WordCategoriesMask & (1 << (int)category)) != 0;

        /// <summary>16 bytes, representing the chars 0 through 127, with a 1 for a bit where that char is a word char.</summary>
        private static ReadOnlySpan<byte> WordCharAsciiLookup =>
        [
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xFF, 0x03,
            0xFE, 0xFF, 0xFF, 0x87, 0xFE, 0xFF, 0xFF, 0x07
        ];

        /// <summary>Mask of Unicode categories that combine to form [\\w]</summary>
        private const int WordCategoriesMask =
            1 << (int)UnicodeCategory.UppercaseLetter |
            1 << (int)UnicodeCategory.LowercaseLetter |
            1 << (int)UnicodeCategory.TitlecaseLetter |
            1 << (int)UnicodeCategory.ModifierLetter |
            1 << (int)UnicodeCategory.OtherLetter |
            1 << (int)UnicodeCategory.NonSpacingMark |
            1 << (int)UnicodeCategory.DecimalDigitNumber |
            1 << (int)UnicodeCategory.ConnectorPunctuation;

        #endregion ReplaceAll (from JDK String)

        #region Private helpers

        internal readonly struct TextMatch
        {
            public TextMatch(int index, int length)
            {
                Index = index;
                Length = length;
            }

            public int Index { get; }
            public int Length { get; }
        }

        internal readonly struct TextMatchWithSubstitution
        {
            public TextMatchWithSubstitution(
                int index,
                int length,
                int replacementIndex,
                int replacementLength)
            {
                Index = index;
                Length = length;
                ReplacementIndex = replacementIndex;
                ReplacementLength = replacementLength;
            }

            public int Index { get; }
            public int Length { get; }
            public int ReplacementIndex { get; }
            public int ReplacementLength { get; }
        }

        private sealed class RegexGroupMetadata
        {
            private readonly string[] groupNames;
            private readonly int[] groupNumbers;

            private RegexGroupMetadata(string[] groupNames, int[] groupNumbers)
            {
                this.groupNames = groupNames;
                this.groupNumbers = groupNumbers;
            }

            public int LastGroupNumber
                // The last group number is always the largest. Note that if
                // there are no groups, this will return group 0, which is the whole match.
                => groupNumbers[groupNumbers.Length - 1];

            public static RegexGroupMetadata Create(Regex pattern)
            {
                return new RegexGroupMetadata(
                    pattern.GetGroupNames(),
                    pattern.GetGroupNumbers());
            }

            public bool ContainsGroupNumber(int groupNumber)
            {
                for (int i = 0; i < groupNumbers.Length; i++)
                {
                    if (groupNumbers[i] == groupNumber)
                        return true;
                }

                return false;
            }

            public bool TryGetGroupNumber(ReadOnlySpan<char> groupName, out int groupNumber)
            {
                if (TryParseGroupNumber(groupName, out groupNumber, out bool overflow))
                    return !overflow && ContainsGroupNumber(groupNumber);

                for (int i = 0; i < groupNames.Length; i++)
                {
                    if (groupName.SequenceEqual(groupNames[i].AsSpan()))
                    {
                        groupNumber = groupNumbers[i];
                        return true;
                    }
                }

                groupNumber = 0;
                return false;
            }
        }

        #endregion Private helpers
    }
}
