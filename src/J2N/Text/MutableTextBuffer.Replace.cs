// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using J2N.CodeGeneration;
using J2N.Collections.Generic;
using System;
using System.Buffers;
using System.Diagnostics;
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
        internal void ReplaceAllInternal(Regex pattern, ReadOnlySpan<char> newValue, int replaceCount = default)
        {
            if (pattern is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.pattern);
            if (replaceCount < 0)
                ThrowHelper.ThrowArgumentOutOfRangeException_NeedNonNegNum(replaceCount, ExceptionArgument.replaceCount);

            ReplaceAllCore(pattern, newValue, 0, Length, replaceCount);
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
        internal void ReplaceAllInternal(string pattern, ReadOnlySpan<char> newValue, int replaceCount = default)
        {
            if (pattern is null)
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.pattern);
            if (replaceCount < 0)
                ThrowHelper.ThrowArgumentOutOfRangeException_NeedNonNegNum(replaceCount, ExceptionArgument.replaceCount);

            ReplaceAllCore(pattern, newValue, 0, Length, replaceCount);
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
        internal void ReplaceAllInternal(Regex pattern, ReadOnlySpan<char> newValue, int startIndex, int count, int replaceCount = default)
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

            ReplaceAllCore(pattern, newValue, startIndex, count, replaceCount);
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
        internal void ReplaceAllInternal(string pattern, ReadOnlySpan<char> newValue, int startIndex, int count, int replaceCount = default)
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

            ReplaceAllCore(pattern, newValue, startIndex, count, replaceCount);
        }

        private void ReplaceAllCore(Regex pattern, ReadOnlySpan<char> newValue, int startIndex, int count, int replaceCount)
        {
            if (RequiresReplacementParsing(newValue))
            {
                ReplaceAllWithReplacements(pattern, newValue, startIndex, count, replaceCount);
                return;
            }

            var replacements = new ValueListBuilder<TextMatch>(stackalloc TextMatch[64]);

            try
            {
                FindMatches(ref replacements, pattern, m_Chars.AsSpan(0, m_Position), startIndex, count, replaceCount);

                if (replacements.Length == 0)
                    return;

                ReplaceMatches(ref replacements, newValue, startIndex, count);
            }
            finally
            {
                replacements.Dispose();
            }
        }

        private void ReplaceAllCore(string pattern, ReadOnlySpan<char> newValue, int startIndex, int count, int replaceCount)
        {
            if (RequiresReplacementParsing(newValue))
            {
                ReplaceAllWithReplacements(pattern, newValue, startIndex, count, replaceCount);
                return;
            }

            var replacements = new ValueListBuilder<TextMatch>(stackalloc TextMatch[64]);

            try
            {
                FindMatches(ref replacements, m_Chars.AsSpan(0, m_Position), pattern, startIndex, count, replaceCount);

                if (replacements.Length == 0)
                    return;

                ReplaceMatches(ref replacements, newValue, startIndex, count);
            }
            finally
            {
                replacements.Dispose();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool RequiresReplacementParsing(ReadOnlySpan<char> replacement)
        {
            // If the regex contains a backslash or dollar sign, we need to parse the replacement string
            // to handle backreferences and escape sequences.
            return replacement.IndexOfAny('\\', '$') >= 0;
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
        private void ReplaceMatches(ref ValueListBuilder<TextMatch> replacements, ReadOnlySpan<char> newValue, int startIndex, int count)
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

                prefixDelta += (long)newValue.Length - match.Length;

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
                ReplaceMatchesWithExpansion(ref replacements, delta, newValue, startIndex, count);
                return;
            }

            if (!canReplaceLeftToRight && !canReplaceRightToLeft)
            {
                // Neither in-place direction is safe. Snapshot the original
                // source, then write the result back into the existing buffer.
                ReplaceMatchesWithSnapshot(ref replacements, delta, newValue, startIndex, count);
                return;
            }

            // If both directions are safe, prefer right-to-left. This preserves
            // the existing behavior for the zero-delta case.
            bool replaceLeftToRight = canReplaceLeftToRight && !canReplaceRightToLeft;

            if (newValue.Overlaps(m_Chars))
            {
                ReplaceMatchesOverlapping(ref replacements, delta, newValue, startIndex, count, replaceLeftToRight);
                return;
            }

            ReplaceMatchesCore(ref replacements, delta, newValue, startIndex, count, replaceLeftToRight);
        }

        private void ReplaceMatchesWithSnapshot(ref ValueListBuilder<TextMatch> replacements, int delta, ReadOnlySpan<char> newValue, int startIndex, int count)
        {
            int originalLength = m_Position;
            int finalLength = originalLength + delta;

            char[]? snapshotBuffer = null;
            char[]? replacementBuffer = null;

            try
            {
                Span<char> snapshot = originalLength <= CharStackBufferSize
                    ? stackalloc char[originalLength]
                    : (snapshotBuffer = LocalArrayPool.Instance.Rent(originalLength)).AsSpan(0, originalLength);

                m_Chars.AsSpan(0, originalLength).CopyTo(snapshot);

                scoped ReadOnlySpan<char> replacement = newValue;
                scoped Span<char> replacementSnapshot = default;

                if (newValue.Overlaps(m_Chars, out int offset))
                {
                    if (offset >= 0 &&
                        offset <= originalLength &&
                        newValue.Length <= originalLength - offset)
                    {
                        // The replacement is entirely inside the logical contents
                        // that we have already snapshotted.
                        replacement = snapshot.Slice(offset, newValue.Length);
                    }
                    else
                    {
                        // The replacement overlaps the array, but cannot be
                        // represented as a slice of the logical source snapshot.
                        replacementSnapshot = newValue.Length <= CharStackBufferSize
                            ? stackalloc char[newValue.Length]
                            : (replacementBuffer = LocalArrayPool.Instance.Rent(newValue.Length)).AsSpan(0, newValue.Length);

                        newValue.CopyTo(replacementSnapshot);
                        replacement = replacementSnapshot;
                    }
                }

                ReplaceMatchesLeftToRight(
                    snapshot,
                    m_Chars,
                    ref replacements,
                    replacement,
                    originalLength,
                    startIndex,
                    count);

                m_Position = finalLength;
            }
            finally
            {
                if (replacementBuffer is not null)
                    LocalArrayPool.Instance.Return(replacementBuffer);
                if (snapshotBuffer is not null)
                    LocalArrayPool.Instance.Return(snapshotBuffer);
            }
        }

        //private void ReplaceMatches(ref ValueListBuilder<TextMatch> replacements, int delta, ReadOnlySpan<char> newValue, int startIndex, int count)
        //{
        //    Debug.Assert((uint)startIndex <= (uint)Length);
        //    Debug.Assert(count >= 0);
        //    Debug.Assert(startIndex <= Length - count);

        //    bool replaceLeftToRight = delta < 0;

        //    if ((uint)delta + (uint)m_Position <= (uint)m_Chars.Length)
        //    {
        //        if (newValue.Overlaps(m_Chars))
        //        {
        //            ReplaceMatchesOverlapping(ref replacements, delta, newValue, startIndex, count, replaceLeftToRight);
        //            return;
        //        }

        //        ReplaceMatchesCore(ref replacements, delta, newValue, startIndex, count, replaceLeftToRight);
        //    }
        //    else
        //    {
        //        ReplaceMatchesWithExpansion(ref replacements, delta, newValue, startIndex, count);
        //    }
        //}

        private void ReplaceMatchesCore(scoped ref ValueListBuilder<TextMatch> replacements, int delta, scoped ReadOnlySpan<char> newValue, int startIndex, int count, bool replaceLeftToRight)
        {
            Debug.Assert((uint)(m_Position + delta) <= (uint)m_Chars.Length);

            int originalLength = m_Position;
            int finalLength = originalLength + delta;

            if (replaceLeftToRight)
            {
                ReplaceMatchesLeftToRight(m_Chars, m_Chars, ref replacements, newValue, originalLength, startIndex, count);
            }
            else
            {
                ReplaceMatchesRightToLeft(m_Chars, m_Chars, ref replacements, newValue, originalLength, finalLength, startIndex, count);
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

        private void ReplaceMatchesWithExpansion(ref ValueListBuilder<TextMatch> replacements, int delta, ReadOnlySpan<char> newValue, int startIndex, int count)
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

            ReplaceMatchesLeftToRight(source, destination, ref replacements, newValue, originalLength, startIndex, count);

            m_Chars = newArray;
            m_Position = finalLength;
            allocator.Return(oldArray);
        }

        private static void ReplaceMatchesLeftToRight(scoped ReadOnlySpan<char> source, scoped Span<char> destination,
            scoped ref ValueListBuilder<TextMatch> replacements, scoped ReadOnlySpan<char> newValue,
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
                newValue.CopyTo(destination.Slice(destinationIndex));
                destinationIndex += newValue.Length;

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
            scoped ref ValueListBuilder<TextMatch> replacements, scoped ReadOnlySpan<char> newValue,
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
                destinationEnd -= newValue.Length;

                newValue.CopyTo(destination.Slice(destinationEnd));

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

        private void ReplaceAllWithReplacements(Regex pattern, ReadOnlySpan<char> newValue, int startIndex, int count, int replaceCount)
        {
            string input = m_Chars.AsSpan(0, m_Position).ToString();
            ReadOnlySpan<char> source = input.AsSpan();

            RegexGroupMetadata groupMetadata = RegexGroupMetadata.Create(pattern);
            MatchCollection matches = pattern.Matches(input);

            var replacements = new ValueListBuilder<TextMatchWithReplacement>(stackalloc TextMatchWithReplacement[32]);
            var replacementBuilder = new ValueStringBuilder(stackalloc char[256]);

            try
            {
                int rangeEnd = startIndex + count;

                foreach (Match match in matches)
                {
                    if (!AppendMatchWithReplacement(
                        ref replacements,
                        ref replacementBuilder,
                        newValue,
                        source,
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
                    return;

                // MatchCollection enumerates right-to-left for a RightToLeft regex.
                // Restore ascending source-index order without moving replacement text.
                if (pattern.RightToLeft)
                    replacements.Reverse();

                ReplaceMatchesWithReplacements(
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

        private void ReplaceAllWithReplacements(string pattern, ReadOnlySpan<char> newValue, int startIndex, int count, int replaceCount)
        {
            string input = m_Chars.AsSpan(0, m_Position).ToString();
            ReadOnlySpan<char> source = input.AsSpan();

            // The static Regex API does not expose group metadata. Parse the pattern
            // instead of constructing a Regex instance just to obtain that metadata.
            RegexGroupMetadata groupMetadata = RegexGroupMetadata.Parse(pattern);

            MatchCollection matches = Regex.Matches(input, pattern);

            var replacements = new ValueListBuilder<TextMatchWithReplacement>(stackalloc TextMatchWithReplacement[32]);
            var replacementBuilder = new ValueStringBuilder(stackalloc char[256]);

            try
            {
                int rangeEnd = startIndex + count;

                foreach (Match match in matches)
                {
                    if (!AppendMatchWithReplacement(
                        ref replacements,
                        ref replacementBuilder,
                        newValue,
                        source,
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
                    return;

                ReplaceMatchesWithReplacements(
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

        private void ReplaceMatchesWithReplacements(
            ref ValueListBuilder<TextMatchWithReplacement> replacements,
            ReadOnlySpan<char> replacementBuffer,
            int startIndex,
            int count)
        {
            long totalDelta = 0;
            long prefixDelta = 0;
            bool canReplaceLeftToRight = true;

            for (int i = 0; i < replacements.Length; i++)
            {
                TextMatchWithReplacement match = replacements[i];
                long matchDelta = (long)match.ReplacementLength - match.Length;

                totalDelta += matchDelta;
                prefixDelta += matchDelta;

                if (prefixDelta > 0)
                    canReplaceLeftToRight = false;
            }

            long suffixDelta = 0;
            bool canReplaceRightToLeft = true;

            for (int i = replacements.Length - 1; i >= 0; i--)
            {
                TextMatchWithReplacement match = replacements[i];
                suffixDelta += (long)match.ReplacementLength - match.Length;

                if (suffixDelta < 0)
                    canReplaceRightToLeft = false;
            }

            if (totalDelta < int.MinValue || totalDelta > int.MaxValue)
                throw new OutOfMemoryException();

            int delta = (int)totalDelta;

            long finalLengthLong = (long)m_Position + delta;

            if (finalLengthLong < 0 ||
                finalLengthLong > m_MaxCapacity ||
                finalLengthLong > int.MaxValue)
            {
                throw new OutOfMemoryException();
            }

            int finalLength = (int)finalLengthLong;

            if (finalLength <= m_Chars.Length)
            {
                if (canReplaceLeftToRight)
                {
                    ReplaceMatchesWithReplacementsLeftToRight(
                        m_Chars,
                        m_Chars,
                        m_Position,
                        ref replacements,
                        replacementBuffer);
                }
                else if (canReplaceRightToLeft)
                {
                    ReplaceMatchesWithReplacementsRightToLeft(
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
                    char[] newChars = allocator.Allocate(m_Chars.Length);

                    ReplaceMatchesWithReplacementsLeftToRight(
                        m_Chars,
                        newChars,
                        m_Position,
                        ref replacements,
                        replacementBuffer);

                    char[] oldChars = m_Chars;
                    m_Chars = newChars;

                    allocator.Return(oldChars);
                }
            }
            else
            {
                // The final result exceeds the existing capacity.
                int newCapacity = CalculateNewArrayLength(delta);

                if (newCapacity < finalLength || newCapacity > m_MaxCapacity)
                    throw new OutOfMemoryException();

                char[] newChars = allocator.Allocate(newCapacity);

                ReplaceMatchesWithReplacementsLeftToRight(
                    m_Chars,
                    newChars,
                    m_Position,
                    ref replacements,
                    replacementBuffer);

                char[] oldChars = m_Chars;
                m_Chars = newChars;
                m_Position = finalLength;

                allocator.Return(oldChars);
            }

            m_Position = finalLength;

            //Debug.Assert(m_Position == finalLength);
            Debug.Assert(startIndex >= 0);
            Debug.Assert(count >= 0);
            //Debug.Assert((long)startIndex + count <= m_Position - delta);
        }

        private static void ReplaceMatchesWithReplacementsLeftToRight(
            char[] source,
            char[] destination,
            int sourceLength,
            ref ValueListBuilder<TextMatchWithReplacement> replacements,
            ReadOnlySpan<char> replacementBuffer)
        {
            int sourceIndex = 0;
            int destinationIndex = 0;

            for (int i = 0; i < replacements.Length; i++)
            {
                TextMatchWithReplacement match = replacements[i];

                // Copy the unchanged text preceding this match.
                int unchangedLength = match.Index - sourceIndex;

                source.AsSpan(sourceIndex, unchangedLength).CopyTo(
                    destination.AsSpan(destinationIndex, unchangedLength));

                sourceIndex += unchangedLength;
                destinationIndex += unchangedLength;

                // Copy the replacement text.
                ReadOnlySpan<char> replacement = replacementBuffer.Slice(
                    match.ReplacementIndex,
                    match.ReplacementLength);

                replacement.CopyTo(destination.AsSpan(destinationIndex, replacement.Length));

                sourceIndex += match.Length;
                destinationIndex += replacement.Length;
            }

            // Copy the remaining unchanged text, including the suffix.
            int remainingLength = sourceLength - sourceIndex;

            source.AsSpan(sourceIndex, remainingLength).CopyTo(
                destination.AsSpan(destinationIndex, remainingLength));
        }

        private static void ReplaceMatchesWithReplacementsRightToLeft(
            char[] source,
            char[] destination,
            int sourceLength,
            int finalLength,
            ref ValueListBuilder<TextMatchWithReplacement> replacements,
            ReadOnlySpan<char> replacementBuffer)
        {
            int sourceIndex = sourceLength;
            int destinationIndex = finalLength;

            for (int i = replacements.Length - 1; i >= 0; i--)
            {
                TextMatchWithReplacement match = replacements[i];

                int matchEnd = match.Index + match.Length;

                // Copy the unchanged text following this match.
                int unchangedLength = sourceIndex - matchEnd;

                destinationIndex -= unchangedLength;

                source.AsSpan(matchEnd, unchangedLength).CopyTo(
                    destination.AsSpan(destinationIndex, unchangedLength));

                sourceIndex = match.Index;

                // Copy the replacement text.
                destinationIndex -= match.ReplacementLength;

                replacementBuffer.Slice(
                    match.ReplacementIndex,
                    match.ReplacementLength).CopyTo(
                        destination.AsSpan(destinationIndex, match.ReplacementLength));
            }

            // Copy the unchanged prefix preceding the first match.
            source.AsSpan(0, sourceIndex).CopyTo(
                destination.AsSpan(0, sourceIndex));
        }

        private static void AppendReplacement(
            ref ValueStringBuilder replacementBuilder,
            ReadOnlySpan<char> replacement,
            ReadOnlySpan<char> source,
            Match match,
            RegexGroupMetadata groupMetadata)
        {
            int position = 0;

            while (position < replacement.Length)
            {
                int specialIndex = replacement.Slice(position).IndexOfAny('\\', '$');

                if (specialIndex < 0)
                {
                    replacementBuilder.Append(replacement.Slice(position));
                    break;
                }

                specialIndex += position;

                // Append the ordinary text preceding the special character.
                if (specialIndex > position)
                {
                    replacementBuilder.Append(
                        replacement.Slice(position, specialIndex - position));
                }

                char specialChar = replacement[specialIndex];
                position = specialIndex + 1;

                if (specialChar == '\\')
                {
                    if (position >= replacement.Length)
                    {
                        throw new ArgumentException(
                            "A replacement string cannot end with an escape character.",
                            nameof(replacement));
                    }

                    // In replacement syntax, a backslash escapes the next character.
                    replacementBuilder.Append(replacement[position++]);
                    continue;
                }

                // A dollar sign must be followed by a group number or a named group.
                if (position >= replacement.Length)
                {
                    throw new ArgumentException(
                        "A replacement string contains an incomplete group reference.",
                        nameof(replacement));
                }

                int groupNumber;

                if (replacement[position] == '{')
                {
                    int nameStart = position + 1;
                    int closingBrace = replacement.Slice(nameStart).IndexOf('}');

                    if (closingBrace < 0)
                    {
                        throw new ArgumentException(
                            "A named group reference is missing its closing brace.",
                            nameof(replacement));
                    }

                    if (closingBrace == 0)
                    {
                        throw new ArgumentException(
                            "A named group reference cannot be empty.",
                            nameof(replacement));
                    }

                    ReadOnlySpan<char> groupName =
                        replacement.Slice(nameStart, closingBrace);

                    if (!groupMetadata.TryGetGroupNumber(groupName, out groupNumber))
                    {
                        throw new ArgumentException(
                            "The replacement string refers to an undefined group.",
                            nameof(replacement));
                    }

                    position = nameStart + closingBrace + 1;
                }
                else
                {
                    char firstDigit = replacement[position];

                    if ((uint)(firstDigit - '0') > 9)
                    {
                        throw new ArgumentException(
                            "A dollar sign must be followed by a group number or a named group.",
                            nameof(replacement));
                    }

                    groupNumber = firstDigit - '0';

                    if (!groupMetadata.ContainsGroupNumber(groupNumber))
                    {
                        throw new ArgumentException(
                            "The replacement string refers to an undefined group.",
                            nameof(replacement));
                    }

                    position++;

                    // Java-style numeric references start with one digit. Additional
                    // digits are consumed greedily only while the resulting group
                    // number exists.
                    while (position < replacement.Length)
                    {
                        char digit = replacement[position];

                        if ((uint)(digit - '0') > 9)
                            break;

                        int digitValue = digit - '0';

                        if (groupNumber > (int.MaxValue - digitValue) / 10)
                            break;

                        int candidate = groupNumber * 10 + digitValue;

                        if (!groupMetadata.ContainsGroupNumber(candidate))
                            break;

                        groupNumber = candidate;
                        position++;
                    }
                }

                Group group = match.Groups[groupNumber];

                // Group.Value would create a string for each capture. Use its index
                // and length to append directly from the original input instead.
                replacementBuilder.Append(source.Slice(group.Index, group.Length));
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool AppendMatchWithReplacement(
            ref ValueListBuilder<TextMatchWithReplacement> replacements,
            ref ValueStringBuilder replacementBuilder,
            ReadOnlySpan<char> replacement,
            ReadOnlySpan<char> source,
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

            AppendReplacement(
                ref replacementBuilder,
                replacement,
                source,
                match,
                groupMetadata);

            int replacementLength = replacementBuilder.Length - replacementIndex;

            replacements.Append(new TextMatchWithReplacement(
                match.Index,
                match.Length,
                replacementIndex,
                replacementLength));

            return replaceCount == 0 || replacements.Length < replaceCount;
        }

        private static void AppendReplacement(ref ValueStringBuilder replacementBuilder, ReadOnlySpan<char> replacement, Match match, Regex pattern)
        {
            int position = 0;

            while (position < replacement.Length)
            {
                int specialIndex = replacement.Slice(position).IndexOfAny('\\', '$');

                if (specialIndex < 0)
                {
                    replacementBuilder.Append(replacement.Slice(position));
                    break;
                }

                specialIndex += position;

                // Append the ordinary text preceding the special character.
                if (specialIndex > position)
                    replacementBuilder.Append(replacement.Slice(position, specialIndex - position));

                char specialChar = replacement[specialIndex];
                position = specialIndex + 1;

                if (specialChar == '\\')
                {
                    if (position >= replacement.Length)
                        throw new ArgumentException("A replacement string cannot end with an escape character.", nameof(replacement));

                    replacementBuilder.Append(replacement[position++]);
                    continue;
                }

                // A dollar sign must be followed by a group number or a named group.
                if (position >= replacement.Length)
                    throw new ArgumentException("A replacement string contains an incomplete group reference.", nameof(replacement));

                int groupNumber;

                if (replacement[position] == '{')
                {
                    int nameStart = ++position;
                    int closingBrace = replacement.Slice(position).IndexOf('}');

                    if (closingBrace < 0)
                        throw new ArgumentException("A named group reference is missing its closing brace.", nameof(replacement));

                    if (closingBrace == 0)
                        throw new ArgumentException("A named group reference cannot be empty.", nameof(replacement));

                    ReadOnlySpan<char> groupName = replacement.Slice(nameStart, closingBrace);

                    // GroupNumberFromName requires a string. This allocation occurs only
                    // for named group references.
                    groupNumber = pattern.GroupNumberFromName(groupName.ToString());

                    if (groupNumber < 0)
                        throw new ArgumentException("The replacement string refers to an undefined group.", nameof(replacement));

                    position = nameStart + closingBrace + 1;
                }
                else
                {
                    char firstDigit = replacement[position];

                    if ((uint)(firstDigit - '0') > 9)
                        throw new ArgumentException("A dollar sign must be followed by a group number or a named group.", nameof(replacement));

                    groupNumber = firstDigit - '0';

                    if (pattern.GroupNameFromNumber(groupNumber) is null)
                        throw new ArgumentException("The replacement string refers to an undefined group.", nameof(replacement));

                    position++;

                    // Java's numeric group syntax consumes additional digits only
                    // while the resulting group number exists.
                    while (position < replacement.Length)
                    {
                        char digit = replacement[position];

                        if ((uint)(digit - '0') > 9)
                            break;

                        int digitValue = digit - '0';

                        if (groupNumber > (int.MaxValue - digitValue) / 10)
                            break;

                        int candidate = groupNumber * 10 + digitValue;

                        if (pattern.GroupNameFromNumber(candidate) is null)
                            break;

                        groupNumber = candidate;
                        position++;
                    }
                }

                replacementBuilder.Append(match.Groups[groupNumber].Value);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool AppendMatchWithReplacement(
            ref ValueListBuilder<TextMatchWithReplacement> replacements,
            ref ValueStringBuilder replacementBuilder,
            ReadOnlySpan<char> replacement,
            Match match,
            Regex pattern,
            int startIndex,
            int rangeEnd,
            int replaceCount)
        {
            if (match.Index < startIndex || (uint)match.Index + (uint)match.Length > (uint)rangeEnd)
            {
                return true;
            }

            int replacementIndex = replacementBuilder.Length;

            AppendReplacement(ref replacementBuilder, replacement, match, pattern);

            int replacementLength = replacementBuilder.Length - replacementIndex;

            replacements.Append(new TextMatchWithReplacement(
                match.Index,
                match.Length,
                replacementIndex,
                replacementLength));

            return replaceCount == 0 || replacements.Length < replaceCount;
        }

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

        internal readonly struct TextMatchWithReplacement
        {
            public TextMatchWithReplacement(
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

            public static RegexGroupMetadata Create(Regex pattern)
            {
                return new RegexGroupMetadata(
                    pattern.GetGroupNames(),
                    pattern.GetGroupNumbers());
            }

            public static RegexGroupMetadata Parse(string pattern)
            {
                return Parse(pattern, RegexOptions.None);
            }

            private static RegexGroupMetadata Parse(string pattern, RegexOptions initialOptions)
            {
                var namedGroups = new List<string>();
                var optionStack = new List<RegexOptions>();

                RegexOptions options = initialOptions;
                int unnamedGroupCount = 0;
                int index = 0;
                int patternLength = pattern.Length;
                int characterClassDepth = 0;

                while (index < patternLength)
                {
                    char c = pattern[index];

                    if (characterClassDepth != 0)
                    {
                        if (c == '\\')
                        {
                            // An escaped character cannot open or close a class.
                            index += Math.Min(2, patternLength - index);
                            continue;
                        }

                        if (c == '[' && index > 0 && pattern[index - 1] == '-')
                        {
                            // .NET character-class subtraction.
                            characterClassDepth++;
                            index++;
                            continue;
                        }

                        if (c == ']')
                            characterClassDepth--;

                        index++;
                        continue;
                    }

                    if ((options & RegexOptions.IgnorePatternWhitespace) != 0)
                    {
                        if (char.IsWhiteSpace(c))
                        {
                            index++;
                            continue;
                        }

                        if (c == '#')
                        {
                            // Ignore a line comment outside a character class.
                            while (index < patternLength &&
                                pattern[index] != '\r' &&
                                pattern[index] != '\n')
                            {
                                index++;
                            }

                            continue;
                        }
                    }

                    if (c == '\\')
                    {
                        // Escaped parentheses and brackets are not syntax.
                        index += Math.Min(2, patternLength - index);
                        continue;
                    }

                    if (c == '[')
                    {
                        characterClassDepth = 1;
                        index++;
                        continue;
                    }

                    if (c == ')')
                    {
                        if (optionStack.Count != 0)
                        {
                            options = optionStack[optionStack.Count - 1];
                            optionStack.RemoveAt(optionStack.Count - 1);
                        }

                        index++;
                        continue;
                    }

                    if (c != '(')
                    {
                        index++;
                        continue;
                    }

                    // Ordinary capturing group.
                    if (index + 1 >= patternLength || pattern[index + 1] != '?')
                    {
                        if ((options & RegexOptions.ExplicitCapture) == 0)
                            unnamedGroupCount++;

                        optionStack.Add(options);
                        index++;
                        continue;
                    }

                    // Comment group: (?# comment )
                    if (index + 2 < patternLength && pattern[index + 2] == '#')
                    {
                        int commentEnd = pattern.IndexOf(')', index + 3);

                        if (commentEnd < 0)
                            break;

                        index = commentEnd + 1;
                        continue;
                    }

                    // Named or balancing group: (?<name>...) or (?<name-other>...)
                    if (index + 2 < patternLength && pattern[index + 2] == '<')
                    {
                        if (index + 3 < patternLength &&
                            (pattern[index + 3] == '=' || pattern[index + 3] == '!'))
                        {
                            // Positive or negative lookbehind.
                            optionStack.Add(options);
                            index += 4;
                            continue;
                        }

                        int nameEnd = pattern.IndexOf('>', index + 3);

                        if (nameEnd < 0)
                            break;

                        ReadOnlySpan<char> groupName =
                            pattern.AsSpan(index + 3, nameEnd - index - 3);

                        int balancingSeparator = groupName.IndexOf('-');

                        if (balancingSeparator >= 0)
                            groupName = groupName.Slice(0, balancingSeparator);

                        if (!groupName.IsEmpty)
                            AddNamedGroup(namedGroups, groupName);

                        optionStack.Add(options);
                        index = nameEnd + 1;
                        continue;
                    }

                    // Named or balancing group: (?'name'...) or (?'name-other'...)
                    if (index + 2 < patternLength && pattern[index + 2] == '\'')
                    {
                        int nameEnd = pattern.IndexOf('\'', index + 3);

                        if (nameEnd < 0)
                            break;

                        ReadOnlySpan<char> groupName =
                            pattern.AsSpan(index + 3, nameEnd - index - 3);

                        int balancingSeparator = groupName.IndexOf('-');

                        if (balancingSeparator >= 0)
                            groupName = groupName.Slice(0, balancingSeparator);

                        if (!groupName.IsEmpty)
                            AddNamedGroup(namedGroups, groupName);

                        optionStack.Add(options);
                        index = nameEnd + 1;
                        continue;
                    }

                    // Inline options: (?imnsx), (?imnsx-imnsx), or scoped options
                    // such as (?imnsx:...).
                    int optionIndex = index + 2;
                    bool removeOptions = false;
                    bool recognizedOption = false;
                    RegexOptions updatedOptions = options;

                    while (optionIndex < patternLength)
                    {
                        char option = pattern[optionIndex];

                        if (option == '-')
                        {
                            removeOptions = true;
                            optionIndex++;
                            continue;
                        }

                        if (!TryGetOptionFlag(option, out RegexOptions optionFlag))
                            break;

                        recognizedOption = true;

                        if (removeOptions)
                            updatedOptions &= ~optionFlag;
                        else
                            updatedOptions |= optionFlag;

                        optionIndex++;
                    }

                    if (recognizedOption &&
                        optionIndex < patternLength &&
                        (pattern[optionIndex] == ':' || pattern[optionIndex] == ')'))
                    {
                        if (pattern[optionIndex] == ':')
                        {
                            // Scoped options affect only the contents of this group.
                            optionStack.Add(options);
                            options = updatedOptions;
                        }
                        else
                        {
                            // Unscoped options affect the remainder of the current
                            // enclosing group.
                            options = updatedOptions;
                        }

                        index = optionIndex + 1;
                        continue;
                    }

                    // Other (?...) constructs are noncapturing. This includes
                    // lookahead, atomic groups, and conditionals.
                    optionStack.Add(options);
                    index += 2;

                    // A normal named-group conditional, (?(name)yes|no), has a
                    // condition delimiter that is not itself a capturing group.
                    if (index < patternLength && pattern[index] == '(')
                    {
                        int conditionEnd = pattern.IndexOf(')', index + 1);

                        if (conditionEnd >= 0)
                            index = conditionEnd + 1;
                    }
                }

                int totalGroupCount = 1 + unnamedGroupCount + namedGroups.Count;

                var groupNames = new string[totalGroupCount];
                var groupNumbers = new int[totalGroupCount];

                groupNames[0] = "0";
                groupNumbers[0] = 0;

                for (int i = 1; i <= unnamedGroupCount; i++)
                {
                    groupNames[i] = i.ToString(
                        System.Globalization.CultureInfo.InvariantCulture);

                    groupNumbers[i] = i;
                }

                for (int i = 0; i < namedGroups.Count; i++)
                {
                    int groupNumber = unnamedGroupCount + i + 1;
                    groupNames[groupNumber] = namedGroups[i];
                    groupNumbers[groupNumber] = groupNumber;
                }

                return new RegexGroupMetadata(groupNames, groupNumbers);
            }

            private static void AddNamedGroup(List<string> namedGroups, ReadOnlySpan<char> groupName)
            {
                for (int i = 0; i < namedGroups.Count; i++)
                {
                    if (groupName.SequenceEqual(namedGroups[i].AsSpan()))
                        return;
                }

                namedGroups.Add(groupName.ToString());
            }

            private static bool TryGetOptionFlag(char option, out RegexOptions optionFlag)
            {
                switch (option)
                {
                    case 'i':
                        optionFlag = RegexOptions.IgnoreCase;
                        return true;

                    case 'm':
                        optionFlag = RegexOptions.Multiline;
                        return true;

                    case 'n':
                        optionFlag = RegexOptions.ExplicitCapture;
                        return true;

                    case 's':
                        optionFlag = RegexOptions.Singleline;
                        return true;

                    case 'x':
                        optionFlag = RegexOptions.IgnorePatternWhitespace;
                        return true;

                    default:
                        optionFlag = RegexOptions.None;
                        return false;
                }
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
