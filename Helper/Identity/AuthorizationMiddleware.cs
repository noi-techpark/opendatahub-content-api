// SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Newtonsoft.Json;

namespace Helper.Identity
{
    public class AuthorizationMiddleware
    {
        private readonly RequestDelegate _next;

        public AuthorizationMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            //If already a 401 Response is waiting do nothing
            if (context.Response.HasStarted)
            {
                return;
            }

            //GET BEARER TOKEN from Authorization Header
            var bearertoken = "";

            if (context.Request.Headers.ContainsKey("Authorization"))
                bearertoken = context.Request.Headers["Authorization"].ToString();

            if (!string.IsNullOrEmpty(bearertoken) && bearertoken.StartsWith("Bearer"))
            {
                var handler = new JwtSecurityTokenHandler();
                var token = bearertoken.Replace("Bearer", "").Trim();

                var permissions = ReadPermissions(token, handler);

                //Store the permissions as claims
                foreach (var permission in permissions)
                {
                    foreach (var scope in permission.scopes)
                    {
                        var resourceendpointsplitted = permission.rsname.Split('?');
                        var additionalfilter =
                            resourceendpointsplitted.Length > 1
                                ? "_" + resourceendpointsplitted[1]
                                : "";

                        if (context.User.Identities.FirstOrDefault() != null)
                            context
                                .User.Identities.FirstOrDefault()
                                .AddClaim(
                                    new Claim(
                                        ClaimTypes.Role,
                                        resourceendpointsplitted[0] + "_" + scope + additionalfilter
                                    )
                                );
                    }
                }
            }

            await _next(context);
        }

        private static JwtSecurityToken? ReadMyJWTSecurityToken(
            string token,
            JwtSecurityTokenHandler handler
        )
        {
            try
            {
                var jwttoken = handler.ReadJwtToken(token);

                return jwttoken;
            }
            catch
            {
                return null;
            }
        }

        private static IEnumerable<KeyCloakPermissions> ReadPermissions(
            string token,
            JwtSecurityTokenHandler handler
        )
        {
            var jwttoken = ReadMyJWTSecurityToken(token, handler);
            var claim = jwttoken?.Claims.FirstOrDefault(c => c.Type == "odh_permissions");

            if (claim != null)
            {
                try
                {
                    var permissions = JsonConvert.DeserializeObject<
                        Dictionary<string, List<KeyCloakPermissions>>
                    >(claim.Value);

                    if (
                        permissions != null
                        && permissions.TryGetValue("odh-tourism-api", out var clientpermissions)
                    )
                        return clientpermissions?.Where(p =>
                                p != null && p.rsname != null && p.scopes != null
                            ) ?? Enumerable.Empty<KeyCloakPermissions>();
                }
                catch (JsonException)
                {
                    return Enumerable.Empty<KeyCloakPermissions>();
                }
            }

            return Enumerable.Empty<KeyCloakPermissions>();
        }
    }

    public class KeyCloakPermissions
    {
        public List<string> scopes { get; set; }
        public string rsname { get; set; }
    }
}
