// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

namespace Authora.Core.Application.Mfa.StartEnrollment;

/// <summary>
///     The outcome of <see cref="StartTotpEnrollmentService"/>.
/// </summary>
public enum StartTotpEnrollmentStatus
{
    /// <summary>
    ///     The setup was started or continued.
    /// </summary>
    Started,

    /// <summary>
    ///     The User has another second factor but did not complete one in the Session, see <see cref="SecondFactorChangeGuard"/>.
    /// </summary>
    StepUpRequired,

    /// <summary>
    ///     The Session ended in the meantime; the User must sign in again.
    /// </summary>
    SessionEnded
}

/// <summary>
///     The result of <see cref="StartTotpEnrollmentService"/>.
/// </summary>
/// <param name="Status">The outcome.</param>
/// <param name="Enrollment">The secret and the URI for the app, or null unless it was started.</param>
public sealed record StartTotpEnrollmentResult(StartTotpEnrollmentStatus Status, TotpEnrollmentResponse? Enrollment = null);
