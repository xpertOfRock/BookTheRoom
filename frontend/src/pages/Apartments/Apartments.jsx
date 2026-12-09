import { useEffect, useState } from "react";
import { Link as RouterLink, useSearchParams } from "react-router-dom";
import { Button } from "@chakra-ui/react";
import { FaPlus } from "react-icons/fa";
import ApartmentFilter from "../../components/apartment/ApartmentFilter";
import ApartmentCard from "../../components/apartment/ApartmentCard";
import ListingLayout from "../../components/ui/ListingLayout";
import useDebounce from "../../hooks/useDebounce";
import usePageFor from "../../hooks/usePageFor";
import { fetchApartments } from "../../services/apartments";
import { isAuthorized } from "../../services/auth";
import { countryName } from "../../i18n/names";
import { serviceInfo } from "../../constants/hotelServices";
import { useTranslation } from "react-i18next";

// Values must match the backend sort keys ("price", not the entity property name).
const SORT_OPTIONS = [
  { value: "id", label: "hotels.sort.newest" },
  { value: "title", label: "apartments.sort.title" },
  { value: "price", label: "apartments.sort.price" },
];

const EMPTY_FILTERS = { countries: [], minPrice: undefined, maxPrice: undefined, amenities: [] };

function Apartments() {
  const { t } = useTranslation();
  const [searchParams] = useSearchParams();
  const [search, setSearch] = useState(searchParams.get("search") ?? "");
  const [sortItem, setSortItem] = useState("id");
  const [sortOrder, setSortOrder] = useState("desc");
  const [itemsCount, setItemsCount] = useState(12);
  const [filterBy, setFilterBy] = useState(() => {
    const country = searchParams.get("country");
    return country ? { ...EMPTY_FILTERS, countries: [country] } : EMPTY_FILTERS;
  });

  const [result, setResult] = useState({ apartments: [], totalCount: 0, totalPages: 0 });
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);

  const debouncedSearch = useDebounce(search);
  // Price inputs also change on every keystroke.
  const debouncedFilter = useDebounce(filterBy);
  const [page, changePage] = usePageFor(JSON.stringify([debouncedSearch, sortItem, sortOrder, itemsCount, debouncedFilter]));

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setLoadError(false);

    // fetchApartments returns undefined when the request failed (it logs the error itself).
    fetchApartments({ search: debouncedSearch, sortItem, sortOrder, itemsCount, page, ...debouncedFilter })
      .then((response) => {
        if (cancelled) return;
        setLoadError(response === undefined);
        if (response) {
          setResult({ apartments: response.apartments ?? [], totalCount: response.totalCount, totalPages: response.totalPages });
        }
      })
      .catch(() => !cancelled && setLoadError(true))
      .finally(() => !cancelled && setLoading(false));

    return () => {
      cancelled = true;
    };
  }, [debouncedSearch, sortItem, sortOrder, itemsCount, debouncedFilter, page, reloadKey]);

  const activeFilters = [
    ...filterBy.countries.map((c) => ({
      key: `country-${c}`,
      label: countryName(c),
      onRemove: () => setFilterBy((f) => ({ ...f, countries: f.countries.filter((x) => x !== c) })),
    })),
    ...(filterBy.minPrice !== undefined
      ? [{ key: "min", label: t("apartments.from", { price: filterBy.minPrice }), onRemove: () => setFilterBy((f) => ({ ...f, minPrice: undefined })) }]
      : []),
    ...(filterBy.maxPrice !== undefined
      ? [{ key: "max", label: t("apartments.upTo", { price: filterBy.maxPrice }), onRemove: () => setFilterBy((f) => ({ ...f, maxPrice: undefined })) }]
      : []),
    ...filterBy.amenities.map((a) => ({
      key: `amenity-${a}`,
      label: serviceInfo(a).label,
      onRemove: () => setFilterBy((f) => ({ ...f, amenities: f.amenities.filter((x) => x !== a) })),
    })),
  ];

  const resetFilters = () => {
    setSearch("");
    setFilterBy(EMPTY_FILTERS);
  };

  return (
    <ListingLayout
      title={t("nav.apartments")}
      subtitle={t("apartments.subtitle")}
      actions={
        <Button
          as={RouterLink}
          to={isAuthorized() ? "/apartments/create" : "/login"}
          leftIcon={<FaPlus />}
          colorScheme="accent"
        >
          {t("footer.listYourApartment")}
        </Button>
      }
      filters={<ApartmentFilter filter={filterBy} setFilter={setFilterBy} />}
      search={search}
      onSearchChange={setSearch}
      searchPlaceholder={t("apartments.searchPlaceholder")}
      sortOptions={SORT_OPTIONS.map((o) => ({ ...o, label: t(o.label) }))}
      sortItem={sortItem}
      onSortItemChange={setSortItem}
      sortOrder={sortOrder}
      onSortOrderChange={setSortOrder}
      pageSize={itemsCount}
      onPageSizeChange={setItemsCount}
      activeFilters={activeFilters}
      onResetFilters={resetFilters}
      loading={loading}
      loadError={loadError}
      onRetry={() => setReloadKey((k) => k + 1)}
      itemCount={result.apartments.length}
      page={page}
      totalPages={result.totalPages}
      totalCount={result.totalCount}
      onPageChange={changePage}
      emptyTitle={t("apartments.empty")}
    >
      {result.apartments.map((apt) => (
        <ApartmentCard
          key={apt.id}
          id={apt.id}
          name={apt.title}
          address={apt.address}
          preview={apt.preview}
          userScore={apt.userScore}
          createdAt={apt.createdAt}
          price={apt.price}
          amenities={apt.amenities}
        />
      ))}
    </ListingLayout>
  );
}

export default Apartments;
