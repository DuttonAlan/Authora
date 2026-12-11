// Copyright(c) Alan Dutton.
// Licensed under the MIT License.
// See the LICENSE file in the project root for license information.

using Authora.Core.Application.Account;
using Authora.Core.Application.Account.AcceptInvitation;
using Authora.Core.Application.Account.AddPassword;
using Authora.Core.Application.Account.ChangeEmail;
using Authora.Core.Application.Account.ChangePassword;
using Authora.Core.Application.Account.CompleteSignIn;
using Authora.Core.Application.Account.EmailCode;
using Authora.Core.Application.Account.Lockout;
using Authora.Core.Application.Account.PendingSignIn;
using Authora.Core.Application.Account.Profile;
using Authora.Core.Application.Account.RequestEmailVerification;
using Authora.Core.Application.Account.RequestPasswordReset;
using Authora.Core.Application.Account.ResetPassword;
using Authora.Core.Application.Account.RevokeConsent;
using Authora.Core.Application.Account.SecondFactors;
using Authora.Core.Application.Account.Security;
using Authora.Core.Application.Account.Sessions;
using Authora.Core.Application.Account.SignIn;
using Authora.Core.Application.Account.SignInMethods;
using Authora.Core.Application.Account.SignOut;
using Authora.Core.Application.Account.StepUp;
using Authora.Core.Application.Account.VerifyEmail;
using Authora.Core.Application.AdminUi.GetSettings;
using Authora.Core.Application.Appearance;
using Authora.Core.Application.Appearance.Get;
using Authora.Core.Application.Appearance.RemoveBackground;
using Authora.Core.Application.Appearance.RemoveLogo;
using Authora.Core.Application.Appearance.SetBackground;
using Authora.Core.Application.Appearance.SetLogo;
using Authora.Core.Application.Appearance.Update;
using Authora.Core.Application.ApiRoles.Create;
using Authora.Core.Application.ApiRoles.Delete;
using Authora.Core.Application.ApiRoles.GetAll;
using Authora.Core.Application.ApiRoles.Update;
using Authora.Core.Application.Audit.Activity;
using Authora.Core.Application.Audit.Chain;
using Authora.Core.Application.Audit.Export;
using Authora.Core.Application.Audit.Search;
using Authora.Core.Application.Audit.Verify;
using Authora.Core.Application.Users.RecoverAdministrator;
using Authora.Core.Application.Webhooks;
using Authora.Core.Application.Webhooks.Create;
using Authora.Core.Application.Webhooks.Delete;
using Authora.Core.Application.Webhooks.Deliveries;
using Authora.Core.Application.Webhooks.Get;
using Authora.Core.Application.Webhooks.List;
using Authora.Core.Application.Webhooks.RotateSecret;
using Authora.Core.Application.Webhooks.SetEnabled;
using Authora.Core.Application.Webhooks.Test;
using Authora.Core.Application.Webhooks.Update;
using Authora.Core.Application.Authorization;
using Authora.Core.Application.BackchannelLogout;
using Authora.Core.Application.Clients;
using Authora.Core.Application.Clients.AddPostLogoutRedirectUri;
using Authora.Core.Application.Clients.AddRedirectUri;
using Authora.Core.Application.Clients.AllowScope;
using Authora.Core.Application.Clients.CreateSecret;
using Authora.Core.Application.Clients.Delete;
using Authora.Core.Application.Clients.Disable;
using Authora.Core.Application.Clients.DisallowScope;
using Authora.Core.Application.Clients.Enable;
using Authora.Core.Application.Clients.Get;
using Authora.Core.Application.Clients.GetAll;
using Authora.Core.Application.Clients.Register;
using Authora.Core.Application.Clients.RemoveLogo;
using Authora.Core.Application.Clients.RemovePostLogoutRedirectUri;
using Authora.Core.Application.Clients.RemoveRedirectUri;
using Authora.Core.Application.Clients.RevokeSecret;
using Authora.Core.Application.Clients.SetFirstParty;
using Authora.Core.Application.Clients.SetLogo;
using Authora.Core.Application.Clients.SetMfaRequired;
using Authora.Core.Application.Clients.SetPkceOptional;
using Authora.Core.Application.Clients.SetPresentation;
using Authora.Core.Application.Clients.ServeScope;
using Authora.Core.Application.Clients.StopServingScope;
using Authora.Core.Application.Clients.Update;
using Authora.Core.Application.Consents;
using Authora.Core.Application.Consents.Check;
using Authora.Core.Application.Consents.GetAll;
using Authora.Core.Application.Consents.Remember;
using Authora.Core.Application.Consents.Revoke;
using Authora.Core.Application.Email;
using Authora.Core.Application.OAuth;
using Authora.Core.Application.OAuth.Authorize;
using Authora.Core.Application.OAuth.Claims;
using Authora.Core.Application.OAuth.ClientAuthentication;
using Authora.Core.Application.OAuth.Dpop;
using Authora.Core.Application.OAuth.Introspect;
using Authora.Core.Application.OAuth.PushedAuthorization.Consume;
using Authora.Core.Application.OAuth.PushedAuthorization.Push;
using Authora.Core.Application.OAuth.Resources;
using Authora.Core.Application.OAuth.Revoke;
using Authora.Core.Application.OAuth.SignInTarget;
using Authora.Core.Application.OAuth.Token;
using Authora.Core.Application.ExternalSignIn;
using Authora.Core.Application.ExternalSignIn.Complete;
using Authora.Core.Application.ExternalSignIn.CompleteLink;
using Authora.Core.Application.ExternalSignIn.GetIdentities;
using Authora.Core.Application.ExternalSignIn.GetProviders;
using Authora.Core.Application.ExternalSignIn.Start;
using Authora.Core.Application.ExternalSignIn.Unlink;
using Authora.Core.Application.Groups.AddMember;
using Authora.Core.Application.Groups.AssignApiRole;
using Authora.Core.Application.Groups.AssignRole;
using Authora.Core.Application.Groups.Create;
using Authora.Core.Application.Groups.Delete;
using Authora.Core.Application.Groups.Get;
using Authora.Core.Application.Groups.GetAll;
using Authora.Core.Application.Groups.GetMembers;
using Authora.Core.Application.Groups.RemoveMember;
using Authora.Core.Application.Groups.RemoveApiRole;
using Authora.Core.Application.Groups.RemoveRole;
using Authora.Core.Application.Groups.Update;
using Authora.Core.Application.IdentityProviders;
using Authora.Core.Application.IdentityProviders.Create;
using Authora.Core.Application.IdentityProviders.Delete;
using Authora.Core.Application.IdentityProviders.Get;
using Authora.Core.Application.IdentityProviders.GetAll;
using Authora.Core.Application.IdentityProviders.SetEnabled;
using Authora.Core.Application.IdentityProviders.SetSecret;
using Authora.Core.Application.IdentityProviders.Update;
using Authora.Core.Application.Localization;
using Authora.Core.Application.Mfa;
using Authora.Core.Application.Mfa.ConfirmEnrollment;
using Authora.Core.Application.Mfa.GetStatus;
using Authora.Core.Application.Mfa.RegenerateRecoveryCodes;
using Authora.Core.Application.Mfa.Remove;
using Authora.Core.Application.Mfa.StartEnrollment;
using Authora.Core.Application.Oidc;
using Authora.Core.Application.Oidc.EndSession;
using Authora.Core.Application.Oidc.UserInfo;
using Authora.Core.Application.Passkeys;
using Authora.Core.Application.Passkeys.Register;
using Authora.Core.Application.Passkeys.Remove;
using Authora.Core.Application.Passkeys.Rename;
using Authora.Core.Application.Passkeys.SignIn;
using Authora.Core.Application.Passkeys.StartAuthentication;
using Authora.Core.Application.Passkeys.StartRegistration;
using Authora.Core.Application.Permissions.GetAll;
using Authora.Core.Application.EmailTemplates.Get;
using Authora.Core.Application.EmailTemplates.GetAll;
using Authora.Core.Application.EmailTemplates.Reset;
using Authora.Core.Application.EmailTemplates.SendTest;
using Authora.Core.Application.EmailTemplates.Update;
using Authora.Core.Application.Registration;
using Authora.Core.Application.Registration.Confirm;
using Authora.Core.Application.Registration.Get;
using Authora.Core.Application.Registration.Request;
using Authora.Core.Application.Registration.Update;
using Authora.Core.Application.Roles.Create;
using Authora.Core.Application.Roles.Delete;
using Authora.Core.Application.Roles.Get;
using Authora.Core.Application.Roles.GetAll;
using Authora.Core.Application.Roles.GrantPermission;
using Authora.Core.Application.Roles.RevokePermission;
using Authora.Core.Application.Roles.Update;
using Authora.Core.Application.Scopes.Create;
using Authora.Core.Application.Scopes.Delete;
using Authora.Core.Application.Scopes.Get;
using Authora.Core.Application.Scopes.GetAll;
using Authora.Core.Application.Scopes.Update;
using Authora.Core.Application.SigningKeys;
using Authora.Core.Application.SignInPolicies;
using Authora.Core.Application.SignInPolicies.Get;
using Authora.Core.Application.SignInPolicies.Preview;
using Authora.Core.Application.SignInPolicies.Update;
using Authora.Core.Application.SigningKeys.Get;
using Authora.Core.Application.SigningKeys.Maintain;
using Authora.Core.Application.SigningKeys.Revoke;
using Authora.Core.Application.SigningKeys.Rotate;
using Authora.Core.Application.Users;
using Authora.Core.Application.Users.Activate;
using Authora.Core.Application.Users.Approve;
using Authora.Core.Application.Users.AssignApiRole;
using Authora.Core.Application.Users.AssignRole;
using Authora.Core.Application.Users.Create;
using Authora.Core.Application.Users.Deactivate;
using Authora.Core.Application.Users.Delete;
using Authora.Core.Application.Users.Get;
using Authora.Core.Application.Users.GetAll;
using Authora.Core.Application.Users.GetExternalIdentities;
using Authora.Core.Application.Users.GetCurrent;
using Authora.Core.Application.Users.GetApiRoles;
using Authora.Core.Application.Users.GetGroups;
using Authora.Core.Application.Users.GetPermissions;
using Authora.Core.Application.Users.GetRoles;
using Authora.Core.Application.Users.MarkEmailVerified;
using Authora.Core.Application.Users.RemoveApiRole;
using Authora.Core.Application.Users.RemoveExternalIdentity;
using Authora.Core.Application.Users.RemovePasskey;
using Authora.Core.Application.Users.RemoveRole;
using Authora.Core.Application.Users.ResetMfa;
using Authora.Core.Application.Users.RevokeSessions;
using Authora.Core.Application.Users.SendEmailVerification;
using Authora.Core.Application.Users.SendInvitation;
using Authora.Core.Application.Users.SendPasswordReset;
using Authora.Core.Application.Users.SetPassword;
using Authora.Core.Application.Users.Unlock;
using Authora.Core.Application.Users.Update;
using Authora.Core.Telemetry;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Authora.Core;

/// <summary>
///     Defines Extension Methods for the IServiceCollection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    ///     Registeres Application Logic to the Service Collection.
    /// </summary>
    /// <param name="serviceCollection"></param>
    /// <returns></returns>
    public static IServiceCollection AddApplication(this IServiceCollection serviceCollection)
    {
        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<SignInOptions>, SignInOptionsValidator>());
        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<PasswordResetOptions>, PasswordResetOptionsValidator>());
        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<EmailVerificationOptions>, EmailVerificationOptionsValidator>());
        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<InvitationOptions>, InvitationOptionsValidator>());
        serviceCollection.AddTransient<AddPasswordService>();
        serviceCollection.AddTransient<ChangeEmailService>();
        serviceCollection.AddTransient<ChangePasswordService>();
        serviceCollection.AddTransient<GetProfileService>();
        serviceCollection.AddTransient<UpdateProfileService>();
        serviceCollection.AddTransient<UpdateLanguageService>();
        serviceCollection.AddTransient<CompleteSignInService>();
        serviceCollection.AddTransient<GetAccountSecurityService>();
        serviceCollection.AddTransient<GetSignInMethodsService>();
        serviceCollection.AddTransient<GetPendingSignInService>();
        serviceCollection.AddTransient<PendingSignInReader>();
        serviceCollection.AddTransient<RequestEmailVerificationService>();
        serviceCollection.AddTransient<RequestPasswordResetService>();
        serviceCollection.AddTransient<ProcessPasswordResetRequestService>();
        serviceCollection.AddTransient<ResetPasswordService>();
        serviceCollection.AddTransient<RevokeOwnConsentService>();
        serviceCollection.AddTransient<SignInLockout>();
        serviceCollection.AddTransient<SignInService>();
        serviceCollection.AddTransient<FirstStepCompleter>();
        serviceCollection.AddTransient<EmailCodeIssuer>();
        serviceCollection.AddTransient<RequestEmailCodeService>();
        serviceCollection.AddTransient<CompleteEmailCodeService>();
        serviceCollection.AddTransient<StartPasskeySignInService>();
        serviceCollection.AddTransient<PasskeySignInService>();
        serviceCollection.AddTransient<SignInMethodChecker>();
        serviceCollection.AddTransient<ProviderRemovalGuard>();
        serviceCollection.AddTransient<SecondStepPolicy>();
        serviceCollection.AddTransient<GetSignInPolicyService>();
        serviceCollection.AddTransient<UpdateSignInPolicyService>();
        serviceCollection.AddTransient<PreviewSignInPolicyService>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<RegistrationOptions>, RegistrationOptionsValidator>());
        serviceCollection.AddTransient<GetRegistrationPolicyService>();
        serviceCollection.AddTransient<UpdateRegistrationPolicyService>();
        serviceCollection.AddTransient<RequestRegistrationService>();
        serviceCollection.AddTransient<ProcessRegistrationRequestService>();
        serviceCollection.AddTransient<ConfirmRegistrationService>();
        serviceCollection.AddTransient<SessionRevoker>();
        serviceCollection.AddTransient<SignOutService>();
        serviceCollection.AddTransient<StartStepUpService>();
        serviceCollection.AddTransient<ValidateSessionService>();
        serviceCollection.AddTransient<VerifyEmailService>();
        serviceCollection.AddTransient<AcceptInvitationService>();

        serviceCollection.AddSingleton<AuthoraMetrics>();

        serviceCollection.AddSingleton<BrandingCache>();
        serviceCollection.AddTransient<GetBrandingService>();
        serviceCollection.AddTransient<UpdateBrandingService>();
        serviceCollection.AddTransient<SetBrandingLogoService>();
        serviceCollection.AddTransient<RemoveBrandingLogoService>();
        serviceCollection.AddTransient<SetBrandingBackgroundService>();
        serviceCollection.AddTransient<RemoveBrandingBackgroundService>();
        serviceCollection.AddTransient<GetSignInTargetService>();

        // Second factors register themselves as ISecondFactor; without any, signing in needs the password only.
        serviceCollection.AddScoped<SecondFactorRegistry>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<MfaOptions>, MfaOptionsValidator>());
        serviceCollection.TryAddEnumerable(ServiceDescriptor.Scoped<ISecondFactor, TotpSecondFactor>());
        serviceCollection.AddTransient<MfaVerifier>();
        serviceCollection.AddTransient<AdministratorMfaPolicy>();
        serviceCollection.AddTransient<ConfirmTotpEnrollmentService>();
        serviceCollection.AddTransient<GetMfaStatusService>();
        serviceCollection.AddTransient<RegenerateRecoveryCodesService>();
        serviceCollection.AddTransient<RemoveTotpService>();
        serviceCollection.AddTransient<StartTotpEnrollmentService>();

        // Passkeys (WebAuthn), registered after the authenticator app so the pages list the factors in this order.
        serviceCollection.TryAddEnumerable(ServiceDescriptor.Scoped<ISecondFactor, PasskeySecondFactor>());
        serviceCollection.AddTransient<PasskeyChallengeIssuer>();
        serviceCollection.AddTransient<SecondFactorChangeGuard>();
        serviceCollection.AddTransient<PasskeyVerifier>();
        serviceCollection.AddTransient<RegisterPasskeyService>();
        serviceCollection.AddTransient<RemovePasskeyService>();
        serviceCollection.AddTransient<RenamePasskeyService>();
        serviceCollection.AddTransient<StartPasskeyAuthenticationService>();
        serviceCollection.AddTransient<StartPasskeyRegistrationService>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<ExternalSignInOptions>, ExternalSignInOptionsValidator>());
        serviceCollection.AddTransient<CompleteExternalSignInService>();
        serviceCollection.AddTransient<CompletePendingLinkService>();
        serviceCollection.AddTransient<GetExternalIdentitiesService>();
        serviceCollection.AddTransient<GetSignInProvidersService>();
        serviceCollection.AddTransient<StartExternalSignInService>();
        serviceCollection.AddTransient<UnlinkExternalIdentityService>();
        serviceCollection.AddTransient<IssuerValidator>();
        serviceCollection.AddTransient<CreateIdentityProviderService>();
        serviceCollection.AddTransient<DeleteIdentityProviderService>();
        serviceCollection.AddTransient<GetAllIdentityProvidersService>();
        serviceCollection.AddTransient<GetIdentityProviderService>();
        serviceCollection.AddTransient<SetIdentityProviderEnabledService>();
        serviceCollection.AddTransient<SetIdentityProviderSecretService>();
        serviceCollection.AddTransient<UpdateIdentityProviderService>();

        serviceCollection.AddTransient<PermissionEvaluator>();
        serviceCollection.AddTransient<PrivilegeGuard>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AuditChainOptions>, AuditChainOptionsValidator>());
        serviceCollection.AddTransient<SearchAuditEventsService>();
        serviceCollection.AddTransient<GetAuditActivityService>();
        serviceCollection.AddTransient<VerifyAuditChainService>();
        serviceCollection.AddTransient<AuditExportService>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<WebhookOptions>, WebhookOptionsValidator>());
        serviceCollection.AddTransient<CreateWebhookService>();
        serviceCollection.AddTransient<UpdateWebhookService>();
        serviceCollection.AddTransient<SetWebhookEnabledService>();
        serviceCollection.AddTransient<RotateWebhookSecretService>();
        serviceCollection.AddTransient<DeleteWebhookService>();
        serviceCollection.AddTransient<ListWebhooksService>();
        serviceCollection.AddTransient<GetWebhookService>();
        serviceCollection.AddTransient<GetWebhookDeliveriesService>();
        serviceCollection.AddTransient<TestWebhookService>();

        serviceCollection.AddTransient<GetAdminUiSettingsService>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>());
        serviceCollection.AddTransient<EmailTokenIssuer>();
        serviceCollection.AddTransient<EmailTokenRedeemer>();
        serviceCollection.AddTransient<EmailComposer>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<LocalizationOptions>, LocalizationOptionsValidator>());
        serviceCollection.AddSingleton<SupportedLanguages>();

        serviceCollection.AddTransient<GetEmailTemplatesService>();
        serviceCollection.AddTransient<GetEmailTemplateService>();
        serviceCollection.AddTransient<UpdateEmailTemplateService>();
        serviceCollection.AddTransient<ResetEmailTemplateService>();
        serviceCollection.AddTransient<SendTestEmailService>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<OAuthOptions>, OAuthOptionsValidator>());
        serviceCollection.AddTransient<AccessTokenValidator>();
        serviceCollection.AddTransient<ClientAuthenticator>();
        serviceCollection.AddTransient<IntrospectTokenService>();
        serviceCollection.AddTransient<IssueAuthorizationCodeService>();
        serviceCollection.AddTransient<CheckAuthenticationRequirementService>();
        serviceCollection.AddTransient<IssueTokenService>();
        serviceCollection.AddTransient<ResourceResolver>();
        serviceCollection.AddTransient<RevokeTokenService>();
        serviceCollection.AddTransient<TokenIssuer>();
        serviceCollection.AddTransient<ApplicationClaimsReader>();
        serviceCollection.AddTransient<ValidateAuthorizationRequestService>();
        serviceCollection.AddTransient<GetUiLocalesService>();
        serviceCollection.AddTransient<PushAuthorizationRequestService>();
        serviceCollection.AddTransient<ConsumePushedAuthorizationRequestService>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<DpopOptions>, DpopOptionsValidator>());
        serviceCollection.AddTransient<DpopProofValidator>();
        serviceCollection.AddTransient<ResourceAccessValidator>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<OidcOptions>, OidcOptionsValidator>());
        serviceCollection.AddTransient<GetUserInfoService>();
        serviceCollection.AddTransient<IdTokenIssuer>();

        serviceCollection.AddTransient<SigningKeyGenerator>();
        serviceCollection.AddTransient<MaintainSigningKeysService>();
        serviceCollection.AddTransient<GetSigningKeysService>();
        serviceCollection.AddTransient<RotateSigningKeyService>();
        serviceCollection.AddTransient<RevokeSigningKeyService>();

        serviceCollection.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<BackchannelLogoutOptions>, BackchannelLogoutOptionsValidator>());
        serviceCollection.AddTransient<LogoutTokenIssuer>();
        serviceCollection.AddTransient<IdTokenHintReader>();
        serviceCollection.AddTransient<ValidateEndSessionRequestService>();

        serviceCollection.AddTransient<ClientSecretIssuer>();
        serviceCollection.AddTransient<AddPostLogoutRedirectUriService>();
        serviceCollection.AddTransient<AddRedirectUriService>();
        serviceCollection.AddTransient<CreateApiRoleService>();
        serviceCollection.AddTransient<DeleteApiRoleService>();
        serviceCollection.AddTransient<GetApiRolesService>();
        serviceCollection.AddTransient<UpdateApiRoleService>();
        serviceCollection.AddTransient<AllowScopeService>();
        serviceCollection.AddTransient<CreateClientSecretService>();
        serviceCollection.AddTransient<DeleteClientService>();
        serviceCollection.AddTransient<DisableClientService>();
        serviceCollection.AddTransient<DisallowScopeService>();
        serviceCollection.AddTransient<ServeScopeService>();
        serviceCollection.AddTransient<StopServingScopeService>();
        serviceCollection.AddTransient<EnableClientService>();
        serviceCollection.AddTransient<SetFirstPartyService>();
        serviceCollection.AddTransient<SetPkceOptionalService>();
        serviceCollection.AddTransient<SetMfaRequiredService>();
        serviceCollection.AddTransient<GetAllClientsService>();
        serviceCollection.AddTransient<GetClientService>();
        serviceCollection.AddTransient<RegisterClientService>();
        serviceCollection.AddTransient<RemovePostLogoutRedirectUriService>();
        serviceCollection.AddTransient<RemoveRedirectUriService>();
        serviceCollection.AddTransient<RevokeClientSecretService>();
        serviceCollection.AddTransient<UpdateClientService>();
        serviceCollection.AddTransient<SetClientPresentationService>();
        serviceCollection.AddTransient<SetClientLogoService>();
        serviceCollection.AddTransient<RemoveClientLogoService>();

        serviceCollection.AddTransient<CheckConsentService>();
        serviceCollection.AddTransient<ConsentRevoker>();
        serviceCollection.AddTransient<GetUserConsentsService>();
        serviceCollection.AddTransient<RememberConsentService>();
        serviceCollection.AddTransient<RevokeConsentService>();

        serviceCollection.AddTransient<AddGroupMemberService>();
        serviceCollection.AddTransient<AssignGroupApiRoleService>();
        serviceCollection.AddTransient<AssignGroupRoleService>();
        serviceCollection.AddTransient<CreateGroupService>();
        serviceCollection.AddTransient<DeleteGroupService>();
        serviceCollection.AddTransient<GetAllGroupsService>();
        serviceCollection.AddTransient<GetGroupMembersService>();
        serviceCollection.AddTransient<GetGroupService>();
        serviceCollection.AddTransient<RemoveGroupMemberService>();
        serviceCollection.AddTransient<RemoveGroupApiRoleService>();
        serviceCollection.AddTransient<RemoveGroupRoleService>();
        serviceCollection.AddTransient<UpdateGroupService>();

        serviceCollection.AddTransient<GetAllPermissionsService>();

        serviceCollection.AddTransient<CreateRoleService>();
        serviceCollection.AddTransient<DeleteRoleService>();
        serviceCollection.AddTransient<GetAllRolesService>();
        serviceCollection.AddTransient<GetRoleService>();
        serviceCollection.AddTransient<GrantPermissionService>();
        serviceCollection.AddTransient<RevokePermissionService>();
        serviceCollection.AddTransient<UpdateRoleService>();

        serviceCollection.AddTransient<CreateScopeService>();
        serviceCollection.AddTransient<DeleteScopeService>();
        serviceCollection.AddTransient<GetAllScopesService>();
        serviceCollection.AddTransient<GetScopeService>();
        serviceCollection.AddTransient<UpdateScopeService>();

        serviceCollection.AddTransient<ActivateUserService>();
        serviceCollection.AddTransient<ApproveUserService>();
        serviceCollection.AddTransient<AssignUserApiRoleService>();
        serviceCollection.AddTransient<AssignRoleService>();
        serviceCollection.AddTransient<CreateUserService>();
        serviceCollection.AddTransient<DeactivateUserService>();
        serviceCollection.AddTransient<DeleteUserService>();
        serviceCollection.AddTransient<EmailVerificationSender>();
        serviceCollection.AddTransient<InvitationSender>();
        serviceCollection.AddTransient<GetEffectivePermissionsService>();
        serviceCollection.AddTransient<GetCurrentUserService>();
        serviceCollection.AddTransient<GetUserService>();
        serviceCollection.AddTransient<GetUserGroupsService>();
        serviceCollection.AddTransient<GetUserApiRolesService>();
        serviceCollection.AddTransient<GetUserRolesService>();
        serviceCollection.AddTransient<GetAllUsersService>();
        serviceCollection.AddTransient<MarkEmailVerifiedService>();
        serviceCollection.AddTransient<RemoveUserApiRoleService>();
        serviceCollection.AddTransient<RemoveRoleService>();
        serviceCollection.AddTransient<RecoverAdministratorService>();
        serviceCollection.AddTransient<ResetMfaService>();
        serviceCollection.AddTransient<RemoveUserPasskeyService>();
        serviceCollection.AddTransient<RemoveUserExternalIdentityService>();
        serviceCollection.AddTransient<GetUserExternalIdentitiesService>();
        serviceCollection.AddTransient<RevokeUserSessionsService>();
        serviceCollection.AddTransient<SendEmailVerificationService>();
        serviceCollection.AddTransient<SendInvitationService>();
        serviceCollection.AddTransient<SendPasswordResetService>();
        serviceCollection.AddTransient<SetPasswordService>();
        serviceCollection.AddTransient<UnlockUserService>();
        serviceCollection.AddTransient<UpdateUserService>();

        return serviceCollection;
    }
}
