import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable, Injector } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';
import { ProblemDetails } from '../api-client/api-client';
import type { TypedDocumentString } from '../graphql/generated/api';
import { SessionService } from './session.service';

interface GraphqlError {
    message?: string;
    extensions?: {
        code?: string;
        validationErrors?: Record<string, string[]>;
    };
}

interface GraphqlResponse<TResult> {
    data?: TResult;
    errors?: GraphqlError[];
}

// The error codes of the API, as the HTTP status that REST answers in the same case (spec 007, FR-008)
const STATUS_BY_CODE: Record<string, number> = {
    UNAUTHENTICATED: 401,
    BAD_REQUEST: 400,
    NOT_FOUND: 404,
    SERVICE_UNAVAILABLE: 503,
    INTERNAL: 500,
};

// Sends the queries and mutations (spec 007, D12). A failure reaches the caller as the REST client reports it
// (a ProblemDetails with the status and the field errors), so the error handling of the app is the same in both modes.
@Injectable({
    providedIn: 'root',
})
export class GraphqlHttpClientService {
    private readonly http = inject(HttpClient);
    // SessionService depends on ApiService, which depends on this class in GraphQL mode, so it is resolved lazily
    private readonly injector = inject(Injector);
    private readonly url = `${environment.services.api.url}/graphql`;

    // The access token lives only minutes: renew it and send the operation again, once. A refused operation
    // has not run, so repeating it is safe. The HTTP interceptor leaves GraphQL requests to this method.
    async execute<TResult, TVariables>(
        document: TypedDocumentString<TResult, TVariables>,
        variables?: TVariables,
    ): Promise<TResult> {
        try {
            return await this.send(document, variables);
        } catch (error) {
            if ((error as ProblemDetails).status !== 401) {
                throw error;
            }

            const sessionService = this.injector.get(SessionService);
            // false: the refresh token was rejected, SessionService has already ended the session
            if (!(await sessionService.renew())) {
                throw error;
            }

            try {
                return await this.send(document, variables);
            } catch (repeatedError) {
                if ((repeatedError as ProblemDetails).status === 401) {
                    sessionService.onSessionExpired();
                }

                throw repeatedError;
            }
        }
    }

    private async send<TResult, TVariables>(
        document: TypedDocumentString<TResult, TVariables>,
        variables?: TVariables,
    ): Promise<TResult> {
        let response: GraphqlResponse<TResult>;
        try {
            response = await firstValueFrom(
                this.http.post<GraphqlResponse<TResult>>(
                    this.url,
                    { query: document.toString(), variables },
                    { withCredentials: true },
                ),
            );
        } catch (error) {
            // A refusal before execution comes with an HTTP error status and the same body
            const { status, error: body } = error as HttpErrorResponse;
            throw this.toProblem(body?.errors?.[0], status);
        }

        if (response.errors?.length) {
            throw this.toProblem(response.errors[0], 200);
        }

        return response.data as TResult;
    }

    private toProblem(
        error: GraphqlError | undefined,
        httpStatus: number,
    ): ProblemDetails {
        // Without a known code the HTTP status counts; 0 means that no answer arrived
        const status =
            STATUS_BY_CODE[error?.extensions?.code ?? ''] ??
            (httpStatus === 0 || httpStatus >= 400 ? httpStatus : 500);

        return new ProblemDetails({
            status,
            title: error?.message,
            // ErrorService reads the field errors from here
            response: JSON.stringify({
                errors: error?.extensions?.validationErrors,
            }),
        });
    }
}
