import { beforeEach, describe, expect, it, vi } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import {
    HttpTestingController,
    provideHttpClientTesting,
    TestRequest,
} from '@angular/common/http/testing';
import { environment } from '../../environments/environment';
import { ProblemDetails } from '../api-client/api-client';
import { CallSettingsDocument } from '../graphql/generated/api';
import { GraphqlHttpClientService } from './graphql-http-client.service';
import { SessionService } from './session.service';

describe('GraphqlHttpClientService', () => {
    const url = `${environment.services.api.url}/graphql`;
    const data = { callSettings: { iceServerConfiguration: 'ice' } };

    let service: GraphqlHttpClientService;
    let http: HttpTestingController;
    let sessionService: {
        renew: ReturnType<typeof vi.fn>;
        onSessionExpired: ReturnType<typeof vi.fn>;
    };

    beforeEach(() => {
        sessionService = {
            renew: vi.fn().mockResolvedValue(true),
            onSessionExpired: vi.fn(),
        };

        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(),
                provideHttpClientTesting(),
                { provide: SessionService, useValue: sessionService },
            ],
        });

        service = TestBed.inject(GraphqlHttpClientService);
        http = TestBed.inject(HttpTestingController);
    });

    // The request is sent a few microtasks after the previous one failed
    const nextRequest = (): Promise<TestRequest> =>
        vi.waitFor(() => http.expectOne(url));

    const failure = (code: string, extensions: object = {}) => ({
        errors: [{ message: code, extensions: { code, ...extensions } }],
    });

    const refusedBeforeExecution = {
        status: 400,
        statusText: 'Bad Request',
    };

    it('should post the operation and its variables with credentials', async () => {
        const result = service.execute(CallSettingsDocument, {});

        const request = await nextRequest();
        expect(request.request.method).toBe('POST');
        expect(request.request.withCredentials).toBe(true);
        expect(request.request.body).toEqual({
            query: CallSettingsDocument.toString(),
            variables: {},
        });
        request.flush({ data });

        await expect(result).resolves.toEqual(data);
        expect(sessionService.renew).not.toHaveBeenCalled();
    });

    it.each([
        ['UNAUTHENTICATED with HTTP 400', refusedBeforeExecution],
        ['UNAUTHENTICATED with HTTP 200', undefined],
    ])('should renew the session and repeat once on %s', async (_, status) => {
        const result = service.execute(CallSettingsDocument, {});

        (await nextRequest()).flush(failure('UNAUTHENTICATED'), status);
        (await nextRequest()).flush({ data });

        await expect(result).resolves.toEqual(data);
        expect(sessionService.renew).toHaveBeenCalledTimes(1);
    });

    it('should renew the session and repeat once on HTTP 401', async () => {
        const result = service.execute(CallSettingsDocument, {});

        (await nextRequest()).flush(
            { message: 'Unauthorized' },
            { status: 401, statusText: 'Unauthorized' },
        );
        (await nextRequest()).flush({ data });

        await expect(result).resolves.toEqual(data);
        expect(sessionService.renew).toHaveBeenCalledTimes(1);
    });

    it('should fail with 401 without repeating when the renewal is refused', async () => {
        sessionService.renew.mockResolvedValue(false);
        const result = service.execute(CallSettingsDocument, {});
        const expectation = expect(result).rejects.toMatchObject({
            status: 401,
        });

        (await nextRequest()).flush(
            failure('UNAUTHENTICATED'),
            refusedBeforeExecution,
        );

        await expectation;
        http.verify();
    });

    it('should end the session when the repeated request is refused too', async () => {
        const result = service.execute(CallSettingsDocument, {});
        const expectation = expect(result).rejects.toMatchObject({
            status: 401,
        });

        (await nextRequest()).flush(failure('UNAUTHENTICATED'));
        (await nextRequest()).flush(failure('UNAUTHENTICATED'));

        await expectation;
        expect(sessionService.renew).toHaveBeenCalledTimes(1);
        expect(sessionService.onSessionExpired).toHaveBeenCalledTimes(1);
    });

    it('should pass on the failure of a renewal the server could not answer', async () => {
        sessionService.renew.mockRejectedValue({ status: 503 });
        const result = service.execute(CallSettingsDocument, {});
        const expectation = expect(result).rejects.toMatchObject({
            status: 503,
        });

        (await nextRequest()).flush(failure('UNAUTHENTICATED'));

        await expectation;
        expect(sessionService.onSessionExpired).not.toHaveBeenCalled();
    });

    it.each([
        ['BAD_REQUEST', 400],
        ['NOT_FOUND', 404],
        ['SERVICE_UNAVAILABLE', 503],
        ['INTERNAL', 500],
        ['HC0016', 500],
    ])('should report the code %s as status %i', async (code, status) => {
        const result = service.execute(CallSettingsDocument, {});
        const expectation =
            expect(result).rejects.toBeInstanceOf(ProblemDetails);
        const statusExpectation = expect(result).rejects.toMatchObject({
            status,
        });

        (await nextRequest()).flush({ data: null, ...failure(code) });

        await expectation;
        await statusExpectation;
        expect(sessionService.renew).not.toHaveBeenCalled();
    });

    it('should carry the field errors the way a REST response does', async () => {
        const validationErrors = { FirstName: ['First Name is required'] };
        const result = service.execute(CallSettingsDocument, {});
        const caught = result.catch((error) => error);

        (await nextRequest()).flush(
            failure('BAD_REQUEST', { validationErrors }),
        );

        expect(JSON.parse((await caught).response)).toEqual({
            errors: validationErrors,
        });
    });

    it.each([0, 503])(
        'should keep the HTTP status %i of a response that is not a GraphQL one',
        async (status) => {
            const result = service.execute(CallSettingsDocument, {});
            const expectation = expect(result).rejects.toMatchObject({
                status,
            });

            const request = await nextRequest();
            if (status === 0) {
                request.error(new ProgressEvent('error'));
            } else {
                request.flush('down', { status, statusText: 'Unavailable' });
            }

            await expectation;
        },
    );
});
